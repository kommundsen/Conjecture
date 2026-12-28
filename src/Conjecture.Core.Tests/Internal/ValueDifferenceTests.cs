// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Collections;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

using Conjecture.Internal;

namespace Conjecture.Core.Tests.Internal;

public class ValueDifferenceTests
{
    // Each function makes new objects, so that no two of them are the same one.
    public static TheoryData<string, Func<object?>> EqualValues => new()
    {
        { "null", () => null },
        { "NaN", () => double.NaN },
        { "list", () => new List<int> { 1, 2 } },
        { "nested list", () => new List<int[]> { new[] { 1 }, new[] { 2 } } },
        { "query", () => Enumerable.Range(0, 3).Select(i => i * 2) },
        { "record with list", () => new Order("a", [1, 2]) },
        { "class without Equals", () => new Customer { Name = "a", Orders = [new("b", [1])] } },
        { "anonymous", () => new { Name = "a", Items = new[] { 1 } } },
        { "tuple with list", () => (1, new List<int> { 1 }) },
        { "struct with array", () => new Block([1, 2]) },
        { "groups", () => new[] { 1, 2, 3 }.GroupBy(i => i % 2) },
        { "StringBuilder", () => new StringBuilder("a") },
        { "JsonNode", () => JsonNode.Parse("""{ "a": [1] }""") },
        { "JsonElement", () => JsonSerializer.SerializeToElement(new[] { 1 }) },
        { "property that throws", () => new Throwing() },
        { "circle", () => new Node() },
    };

    public static TheoryData<string, object?, object?, string> DifferentValues => new()
    {
        { "null", null, "a", "" },
        { "list", new List<int> { 1, 2 }, new List<int> { 1, 3 }, "[1]" },
        { "order", new[] { 1, 2 }, new[] { 2, 1 }, "[0]" },
        { "length", new[] { 1, 2 }, new[] { 1 }, "" },
        { "duplicates in a set", new HashSet<int> { 1, 2 }, new List<int> { 1, 1 }, "" },
        { "dictionary", new Dictionary<int, int> { [1] = 2 }, new Dictionary<int, int> { [1] = 3 }, "" },
        { "shape of an array", new int[2, 3], new int[3, 2], "" },
        { "record", new Order("a", [1, 2]), new Order("a", [1, 3]), ".Lines[1]" },
        { "hidden field of a record", new Hidden(1), new Hidden(2), ".hidden" },
        { "class", new Customer { Name = "a" }, new Customer { Name = "b" }, ".Name" },
        { "class with hidden fields only", new Closed(1), new Closed(1), "" },
        { "tuple", (1, new[] { 1 }), (1, new[] { 2 }), ".Item2[0]" },
        { "written Equals", new Written(1, 1), new Written(2, 1), "" },
        { "written Equals of a record", new WrittenRecord(1, 1), new WrittenRecord(2, 1), "" },
        { "key of a group", new[] { 1 }.GroupBy(i => "a"), new[] { 1 }.GroupBy(i => "b"), "[0].Key" },
        { "total of a page", new Page([1], 5), new Page([1], 6), ".Total" },
        { "other type", new Circle(1), new Square(1), "" },
        { "StringBuilder", new StringBuilder("a"), new StringBuilder("b"), "" },
        { "stream", new MemoryStream([1]), new MemoryStream([2]), "" },
    };

    [Theory]
    [MemberData(nameof(EqualValues))]
    public void Find_EqualContents_ReturnsNull(string name, Func<object?> create)
    {
        Assert.NotEmpty(name);
        Assert.Null(ValueDifference.Find(create(), create()));
    }

    [Theory]
    [MemberData(nameof(DifferentValues))]
    public void Find_OtherContents_ReturnsThePath(string name, object? expected, object? actual, string path)
    {
        Assert.NotEmpty(name);
        Assert.Equal(path, ValueDifference.Find(expected, actual)?.Path);
    }

    [Fact]
    public void Find_SetsAndDictionariesInOtherOrder_AreEqual()
    {
        Assert.Null(ValueDifference.Find(new HashSet<int> { 1, 2 }, new HashSet<int> { 2, 1 }));
        Assert.Null(ValueDifference.Find(
            new Dictionary<int, int[]> { [1] = [1], [2] = [2] }, new Dictionary<int, int[]> { [2] = [2], [1] = [1] }));
        Assert.Null(ValueDifference.Find(new HashSet<int[]> { new[] { 1 }, new[] { 2 } }, new HashSet<int[]> { new[] { 2 }, new[] { 1 } }));
        Assert.Null(ValueDifference.Find(new HashSet<string?> { null, "a" }, new HashSet<string?> { "a", null }));
        Assert.Null(ValueDifference.Find(new Hashtable { [1] = "a", [2] = "b" }, new Hashtable { [2] = "b", [1] = "a" }));
    }

    [Fact]
    public void Find_SetsAndDictionariesWithOneOtherItem_AreDifferent()
    {
        Assert.NotNull(ValueDifference.Find(new HashSet<int[]> { new[] { 1 }, new[] { 2 } }, new HashSet<int[]> { new[] { 2 }, new[] { 3 } }));
        Assert.NotNull(ValueDifference.Find(
            new Dictionary<int, int[]> { [1] = [1], [2] = [2] }, new Dictionary<int, int[]> { [2] = [1], [1] = [2] }));
        Assert.NotNull(ValueDifference.Find(new Dictionary<int, int> { [1] = 1, [2] = 2 }, new Dictionary<int, int> { [2] = 2, [3] = 1 }));
    }

    [Fact]
    public void Find_ListAndArray_AreEqual()
    {
        Assert.Null(ValueDifference.Find(new List<int> { 1, 2 }, new[] { 1, 2 }));
    }

    [Fact]
    public void Find_WrittenEquals_IgnoresTheRest()
    {
        Assert.Null(ValueDifference.Find(new Written(1, 1), new Written(1, 2)));
        Assert.Null(ValueDifference.Find(new WrittenRecord(1, 1), new WrittenRecord(1, 2)));
    }

    [Fact]
    public void Find_NestedTooDeeply_Throws()
    {
        Assert.Throws<ConjectureException>(() => ValueDifference.Find(new Endless(), new Endless()));
    }

    [Fact]
    public void ReadLazy_EndlessSequence_Stops()
    {
        Assert.IsType<List<object?>>(ValueDifference.ReadLazy(Forever()));
    }

    private static IEnumerable<int> Forever()
    {
        while (true)
        {
            yield return 1;
        }
    }

    private sealed record Order(string Id, List<int> Lines);

    private sealed record Hidden(int Value)
    {
        private readonly int hidden = Value;

        public int Value { get; } = 0;

        public override string ToString()
        {
            return $"{hidden}";
        }
    }

    private sealed class Customer
    {
        public string Name { get; init; } = "";

        public List<Order> Orders { get; init; } = [];
    }

    private sealed class Closed(int value)
    {
        public override string ToString()
        {
            return $"{value}";
        }
    }

    private readonly struct Block(int[] items)
    {
        public int Count => items.Length;
    }

    private sealed class Written(int id, int version)
    {
        public int Id => id;

        public int Version => version;

        public override bool Equals(object? obj)
        {
            return obj is Written other && other.Id == id;
        }

        public override int GetHashCode()
        {
            return id;
        }
    }

    private sealed record WrittenRecord(int Id, int Version)
    {
        public bool Equals(WrittenRecord? other)
        {
            return other?.Id == Id;
        }

        public override int GetHashCode()
        {
            return Id;
        }
    }

    private sealed class Page(int[] items, int total) : IEnumerable<int>
    {
        public int Total => total;

        public IEnumerator<int> GetEnumerator()
        {
            return items.AsEnumerable().GetEnumerator();
        }

        IEnumerator IEnumerable.GetEnumerator()
        {
            return GetEnumerator();
        }
    }

    private abstract record Shape(int Size);

    private sealed record Circle(int Size) : Shape(Size);

    private sealed record Square(int Size) : Shape(Size);

    private sealed class Throwing
    {
        public int Value => throw new InvalidOperationException();
    }

    private sealed class Node
    {
        public Node()
        {
            Parent = this;
        }

        public Node Parent { get; }
    }

    private sealed class Endless
    {
        public Endless Next => new();
    }
}