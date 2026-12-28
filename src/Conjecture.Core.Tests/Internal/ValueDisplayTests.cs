// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Collections.Frozen;
using System.Collections.Immutable;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;

using Conjecture.Internal;

namespace Conjecture.Core.Tests.Internal;

public sealed class ValueDisplayTests
{
    private sealed record Order(string Name, int[] Lines);

    private readonly record struct Pair(string Left, List<string> Right);

    private sealed class Plain
    {
        public int[] Numbers { get; init; } = [];
        public string this[int index] => index.ToString();
        public int Broken => throw new InvalidOperationException();
        public Plain? Next { get; set; }
    }

    private sealed class Named
    {
        public int[] Numbers { get; } = [1];

        public override string ToString()
        {
            return "named";
        }
    }

    private sealed class Empty;

    private sealed class Money(int cents)
    {
        private readonly string currency = "NOK";

        public override string ToString()
        {
            return cents > 0 ? $"{cents} {currency}" : throw new InvalidOperationException();
        }
    }

    private sealed class Period
    {
        public int Days { get; init; }

        public override string ToString()
        {
            throw new FormatException();
        }
    }

    private sealed class Lines : List<int>
    {
        public override string ToString()
        {
            throw new FormatException();
        }
    }

    private sealed class NothingInside
    {
        public override string ToString()
        {
            throw new FormatException();
        }
    }

    private sealed class BrokenFormatter : IValueFormatter<Named>
    {
        public string Format(Named value)
        {
            throw new FormatException();
        }
    }

    private sealed class Outer<T>
    {
        internal sealed class Inner
        {
            public T? Value { get; init; }
        }
    }

    public static TheoryData<object?, string> Values =>
        new()
        {
            { null, "null" },
            { "a\"b", "\"a\\\"b\"" },
            { 'a', "'a'" },
            { DayOfWeek.Monday, "Monday" },
            { new[] { 1, 2 }, "[1, 2]" },
            { new[] { "a", null }, "[\"a\", null]" },
            { new List<int[]> { new[] { 1 }, Array.Empty<int>() }, "[[1], []]" },
            { new HashSet<int> { 1, 2 }, "{1, 2}" },
            { new Dictionary<string, int[]> { ["a"] = [1] }, "{\"a\": [1]}" },
            { (1, new[] { 2 }), "(1, [2])" },
            { KeyValuePair.Create("a", new[] { 1 }), "[\"a\", [1]]" },
            { new Memory<int>([1, 2]), "[1, 2]" },
            { "abcd".AsMemory(1, 2), "['b', 'c']" },
            { new Queue<string>(["a"]), "[\"a\"]" },
            { new[] { "a" }.ToFrozenSet(), "{\"a\"}" },
            { new Dictionary<int, char> { [1] = 'a' }.ToFrozenDictionary(), "{1: 'a'}" },
            { JsonElement.Parse("\"a\""), "\"a\"" },
            { default(JsonElement), "undefined" },
            { JsonNode.Parse("""{ "å": [1.0, null] }"""), """{"å":[1.0,null]}""" },
            { new[] { JsonValue.Create("é") }, "[\"é\"]" },
            { new Order("a", [1, 2]), "Order { Name = \"a\", Lines = [1, 2] }" },
            { new Pair("a", ["b"]), "Pair { Left = \"a\", Right = [\"b\"] }" },
            { new { Lines = new[] { 1 } }, "{ Lines = [1] }" },
            { new Plain { Numbers = [1] }, "Plain { Numbers = [1], Broken = <InvalidOperationException>, Next = null }" },
            { new Named(), "named" },
            { new Outer<int>.Inner { Value = 1 }, "Inner<int> { Value = 1 }" },
            { default(ImmutableArray<int>), "<InvalidOperationException>" },
            { new Version(1, 2), "1.2" },
            { new Money(1), "1 NOK" },
            { new Money(0), "Money { cents = 0, currency = \"NOK\" } (ToString threw InvalidOperationException)" },
            { new[] { new Period { Days = 3 } }, "[Period { Days = 3 } (ToString threw FormatException)]" },
            { new Lines { 1, 2 }, "[1, 2] (ToString threw FormatException)" },
            { new NothingInside(), "NothingInside (ToString threw FormatException)" },
        };

    [Theory]
    [MemberData(nameof(Values))]
    public void Format_ShowsWhatIsInside(object? value, string expected)
    {
        Assert.Equal(expected, ValueDisplay.Format(value));
    }

    [Fact]
    public void Format_FormatterThrows_ShowsTheValueWithoutIt()
    {
        FormatterRegistry.Register(new BrokenFormatter());
        try
        {
            Assert.Equal("named (The formatter threw FormatException)", ValueDisplay.Format(new Named()));
        }
        finally
        {
            FormatterRegistry.Register<Named>(null);
        }
    }

    [Fact]
    public async Task ForAll_ToStringThrows_ShowsTheFailingExample()
    {
        var ex = await Assert.ThrowsAsync<PropertyFailedException>(
            static () => Property.ForAll(Strategy.Integers(-100, 100).Select(static cents => new Money(cents)), static money => money.ToString() != "", new() { Seed = 1UL }));

        Assert.Contains("value = Money { cents = 0, currency = \"NOK\" } (ToString threw InvalidOperationException)", ex.Message);
    }

    [Fact]
    public void HaveSameContent_ValuesOfDotNet_LooksInside()
    {
        Assert.True(ValueParts.HaveSameContent(JsonElement.Parse("[1]"), JsonElement.Parse("[1]")));
        Assert.False(ValueParts.HaveSameContent(JsonElement.Parse("[1]"), JsonElement.Parse("[2]")));
        Assert.True(ValueParts.HaveSameContent(new Memory<int>([1]), new Memory<int>([1])));
        Assert.False(ValueParts.HaveSameContent(new Memory<int>([1]), new Memory<int>([2])));
        Assert.False(ValueParts.HaveSameContent(1, 2));
        Assert.False(ValueParts.HaveSameContent("a", "b"));
    }

    [Fact]
    public void Format_TypeWithoutMembers_ShowsItsName()
    {
        Assert.EndsWith("Empty", ValueDisplay.Format(new Empty()));
    }

    [Fact]
    public void Format_FrameworkTypeWithoutToString_DoesNotReadProperties()
    {
        using MemoryStream stream = new();

        Assert.Equal("System.IO.MemoryStream", ValueDisplay.Format(stream));
    }

    [Fact]
    public void Format_Cycle_Ends()
    {
        Plain plain = new();
        plain.Next = plain;

        Assert.Contains("Plain { … }", ValueDisplay.Format(plain));
    }

    [Fact]
    public void Format_NumbersAndTimes_AreCompleteAndTheSameInEveryCulture()
    {
        var before = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("nb-NO");
        try
        {
            DateTime moment = new(2024, 2, 29, 12, 30, 0, DateTimeKind.Utc);

            Assert.Equal("1.50", ValueDisplay.Format(1.50m));
            Assert.Equal("0.5", ValueDisplay.Format((Half)0.5));
            Assert.Equal("2024-02-29T12:30:00.0000001Z", ValueDisplay.Format(moment.AddTicks(1)));
            Assert.Equal("2024-02-29T12:30:00+00:00", ValueDisplay.Format(new DateTimeOffset(moment)));
            Assert.Equal("2024-02-29", ValueDisplay.Format(DateOnly.FromDateTime(moment)));
            Assert.Equal("12:30:00", ValueDisplay.Format(TimeOnly.FromDateTime(moment)));
        }
        finally
        {
            CultureInfo.CurrentCulture = before;
        }
    }

    [Fact]
    public void Format_EndlessSequence_Ends()
    {
        static IEnumerable<int> Endless()
        {
            while (true)
            {
                yield return 1;
            }
        }

        Assert.EndsWith("1, …]", ValueDisplay.Format(Endless()));
    }

    [Fact]
    public async Task ForAll_ArrayFails_ShowsTheElements()
    {
        var ex = await Assert.ThrowsAsync<PropertyFailedException>(
            static () => Property.ForAll(Strategy.Arrays(Strategy.Integers(0, 100), 0, 5), static xs => xs.All(static x => x < 10), new() { Seed = 1UL }));

        Assert.Contains("value = [10]", ex.Message);
    }

    [Fact]
    public void Format_ObjectThatContainsItself_ShowsItOnce()
    {
        Parent parent = new() { Name = "Ann" };
        parent.Children.Add(new() { Parent = parent });
        List<object> list = [];
        list.Add(list);

        Assert.Equal("Parent { Name = \"Ann\", Children = [Child { Parent = Parent { … } }] }", ValueDisplay.Format(parent));
        Assert.Equal("[[…]]", ValueDisplay.Format(list));
    }

    [Fact]
    public void Format_SameObjectNextToItself_ShowsBoth()
    {
        Parent parent = new() { Name = "Ann" };

        Assert.Equal(
            "[Parent { Name = \"Ann\", Children = [] }, Parent { Name = \"Ann\", Children = [] }]",
            ValueDisplay.Format(new[] { parent, parent }));
    }

    private sealed class Parent
    {
        public string? Name { get; init; }

        public List<Child> Children { get; } = [];
    }

    private sealed class Child
    {
        public Parent? Parent { get; init; }
    }

    [Fact]
    public void Format_ThousandsOfItems_ShowsTheFirstOnes()
    {
        var start = "[" + string.Join(", ", Enumerable.Range(0, 100));
        List<int> items = [.. Enumerable.Range(0, 1_001)];

        Assert.Equal($"{start}, … 901 more]", ValueDisplay.Format(items));
        Assert.Equal($"{start}, … 901 more]", ValueDisplay.Format(items.ToArray()));
        Assert.EndsWith(", 999]", ValueDisplay.Format(items[..1_000]));
        Assert.EndsWith(", … 901 more}", ValueDisplay.Format(items.ToDictionary(static i => i)));
        Assert.EndsWith(", … 901 more}", ValueDisplay.Format(items.ToDictionary(static i => i, static i => $"{i}")));
        Assert.EndsWith(", … 901 more }", ValueDisplay.Format(new byte[1_001]));
    }

    [Fact]
    public void Format_ThousandsOfCharacters_ShowsTheFirstOnes()
    {
        var start = Repeat("ab", 500);

        Assert.Equal($"\"{start}\" … 9,000 more characters", ValueDisplay.Format(Repeat("ab", 5_000)));
        Assert.Equal(9_002, ValueDisplay.Format(Repeat("ab", 4_500)).Length);
        Assert.Equal("new string('a', 50000)", ValueDisplay.Format(new string('a', 50_000)));

        // An emoji stays whole.
        Assert.StartsWith($"\"{start[..^1]}\" … 10,000 more", ValueDisplay.Format(start[..^1] + Repeat("😀", 5_000)));

        static string Repeat(string text, int count)
        {
            return string.Concat(Enumerable.Repeat(text, count));
        }
    }
}
