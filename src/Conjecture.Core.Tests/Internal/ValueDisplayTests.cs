// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Collections.Immutable;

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

        public override string ToString() => "named";
    }

    private sealed class Empty;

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
            { new Order("a", [1, 2]), "Order { Name = \"a\", Lines = [1, 2] }" },
            { new Pair("a", ["b"]), "Pair { Left = \"a\", Right = [\"b\"] }" },
            { new { Lines = new[] { 1 } }, "{ Lines = [1] }" },
            { new Plain { Numbers = [1] }, "Plain { Numbers = [1], Broken = <InvalidOperationException>, Next = null }" },
            { new Named(), "named" },
            { new Outer<int>.Inner { Value = 1 }, "Inner<int> { Value = 1 }" },
            { default(ImmutableArray<int>), "<InvalidOperationException>" },
            { new Version(1, 2), "1.2" },
        };

    [Theory]
    [MemberData(nameof(Values))]
    public void Format_ShowsWhatIsInside(object? value, string expected)
    {
        Assert.Equal(expected, ValueDisplay.Format(value));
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
}