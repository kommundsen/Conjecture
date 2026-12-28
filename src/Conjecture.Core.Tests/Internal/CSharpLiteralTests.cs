// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Collections.Immutable;
using System.IO;
using System.Numerics;
using System.Text.Json.Nodes;

using Conjecture.Internal;

namespace Conjecture.Core.Tests.Internal;

public class CSharpLiteralTests
{
    public static TheoryData<object?, Type, string> Values => new()
    {
        { null, typeof(string), "null!" },
        { 3, typeof(int?), "3" },
        { null, typeof(int?), "null" },
        { (byte)5, typeof(byte), "5" },
        { (short)-3, typeof(short?), "-3" },
        { (byte)5, typeof(object), "(byte)5" },
        { (short)-3, typeof(object), "(short)-3" },
        { (sbyte)-3, typeof(IComparable), "(sbyte)-3" },
        { new object[] { (ushort)1, 1 }, typeof(object[]), "[(ushort)1, 1]" },
        { (1, 2, 3, 4, 5, 6, 7, (byte)8, (object)(byte)9), typeof((int, int, int, int, int, int, int, byte, object)), "(1, 2, 3, 4, 5, 6, 7, 8, (byte)9)" },
        { 5L, typeof(long), "5L" },
        { 1.5, typeof(double), "1.5d" },
        { double.NaN, typeof(double), "double.NaN" },
        { 1.50m, typeof(decimal), "1.50m" },
        { "a\"\\\n\u2028é", typeof(string), @"""a\""\\\n\u2028é""" },
        { '\'', typeof(char), @"'\''" },
        { BigInteger.One, typeof(BigInteger), "BigInteger.Parse(\"1\")" },
        { new DateTime(5, DateTimeKind.Utc), typeof(DateTime), "new DateTime(5, DateTimeKind.Utc)" },
        { DayOfWeek.Friday, typeof(DayOfWeek), "DayOfWeek.Friday" },
        { (DayOfWeek)(-9), typeof(DayOfWeek), "(DayOfWeek)(-9)" },
        { (1, "x"), typeof((int, string)), "(1, \"x\")" },
        { new List<int> { 1, 2 }, typeof(List<int>), "[1, 2]" },
        { new[] { new Point(1, 2) }, typeof(IReadOnlyList<Point>), "[new Point(1, 2)]" },
        { ImmutableArray.Create(1), typeof(ImmutableArray<int>), "[1]" },
        { new Dictionary<string, int> { ["a"] = 1 }, typeof(IReadOnlyDictionary<string, int>), "new Dictionary<string, int> { [\"a\"] = 1 }" },
        { new Queue<int>([1, 2]), typeof(Queue<int>), "new Queue<int>([1, 2])" },
        { new Stack<int>([1, 2]), typeof(Stack<int>), "new Stack<int>([1, 2])" },
        { new SortedSet<int> { 1, 2 }, typeof(SortedSet<int>), "[1, 2]" },
        { new Memory<int>([1, 2]), typeof(Memory<int>), "new int[] { 1, 2 }" },
        { KeyValuePair.Create(1, "a"), typeof(KeyValuePair<int, string>), "new KeyValuePair<int, string>(1, \"a\")" },
        { JsonNode.Parse("[\"a\"]"), typeof(JsonArray), """JsonNode.Parse("[\"a\"]")!.AsArray()""" },
        { new Point(1, 2), typeof(object), "new Point(1, 2)" },
        { new Order(new(1, 2)) { Note = "x" }, typeof(Order), "new Order(new Point(1, 2)) { Note = \"x\" }" },
        { new Settable { X = 1 }, typeof(Settable), "new Settable() { X = 1 }" },
    };

    [Theory]
    [MemberData(nameof(Values))]
    public void Of_KnownValue_WritesAnExpression(object? value, Type type, string expected)
    {
        Assert.Equal(expected, new CSharpLiteral().Of(value, type));
    }

    [Fact]
    public void Of_ValueThatHidesItsParts_ReturnsNull()
    {
        Assert.Null(new CSharpLiteral().Of(new MemoryStream(), typeof(MemoryStream)));
        Assert.Null(new CSharpLiteral().Of(new Hidden(3), typeof(Hidden)));
        Assert.Null(new CSharpLiteral().Of(new Counter(), typeof(Counter)));
        Assert.Null(new CSharpLiteral().Of(new List<Hidden> { new(3) }, typeof(List<Hidden>)));
        Assert.Null(new CSharpLiteral().Of(Endless(), typeof(IEnumerable<int>)));
    }

    [Fact]
    public void Of_ObjectThatContainsItself_ReturnsNull()
    {
        Node node = new();
        node.Next = node;

        Assert.Null(new CSharpLiteral().Of(node, typeof(Node)));
    }

    private static IEnumerable<int> Endless()
    {
        while (true)
        {
            yield return 1;
        }
    }

    [Fact]
    public void Of_ManyObjectsThatContainEachOther_ReturnsNullAtOnce()
    {
        List<Group> groups = [.. Enumerable.Range(0, 6).Select(static _ => new Group())];
        foreach (var group in groups)
        {
            group.Others = groups;
        }

        Assert.Null(new CSharpLiteral().Of(groups, typeof(List<Group>)));
    }

    private sealed class Group
    {
        public List<Group>? Others { get; set; }
    }

    private sealed record Point(int X, int Y);

    private sealed record Order(Point At)
    {
        public string? Note { get; init; }
    }

    private sealed class Settable
    {
        public int X { get; set; }
    }

    private sealed class Hidden(int secret)
    {
        public override string ToString()
        {
            return $"{secret}";
        }
    }

    private sealed class Counter
    {
        private int count;

        public void Add()
        {
            count++;
        }

        public override string ToString()
        {
            return $"{count}";
        }
    }

    private sealed class Node
    {
        public Node? Next { get; set; }
    }
}