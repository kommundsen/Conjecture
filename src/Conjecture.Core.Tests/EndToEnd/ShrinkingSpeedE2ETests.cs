// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using Conjecture;
using Conjecture.Internal;

namespace Conjecture.Core.Tests.EndToEnd;

public class ShrinkingSpeedE2ETests
{
    /// <summary>Checks which example each seed ends on, and that it takes no more than <paramref name="maxCalls"/> to get there.</summary>
    private static async Task AssertShrinks<T>(Strategy<T> strategy, Func<T, bool> fails, T expected, int maxCalls)
    {
        for (var seed = 1UL; seed <= 5; seed++)
        {
            var calls = 0;
            ConjectureSettings settings = new() { MaxExamples = 2000, Seed = seed, SaveExamples = false, ReportMultipleBugs = false };
            var result = await TestRunner.Run(settings, data =>
            {
                calls++;
                if (fails(strategy.Generate(data)))
                {
                    throw new InvalidOperationException("fails");
                }
            });

            Assert.False(result.Passed);
            Assert.Equal(expected, strategy.Generate(ConjectureData.ForRecord(result.Counterexample!)));
            Assert.InRange(calls - result.ExampleCount, 0, maxCalls);
        }
    }

    [Fact]
    public async Task Numbers()
    {
        var ints = Strategy.Integers<int>();
        await AssertShrinks(ints, static value => value >= 1000, 1000, 150);
        await AssertShrinks(ints, static value => value <= -1000, -1000, 150);
        await AssertShrinks(ints, static value => value > 1000 && value % 3 == 0, 1002, 200);
        await AssertShrinks(Strategy.Integers<ulong>(), static value => value > 1UL << 40, (1UL << 40) + 1, 200);
        await AssertShrinks(Strategy.Doubles(), static value => value > 1000, 1001.0, 400);
        await AssertShrinks(Strategy.Doubles(), static value => double.IsFinite(value) && value > 1 && value != Math.Floor(value), 1.1, 400);
        await AssertShrinks(Strategy.Floats(), static value => value < -0.5f, -1f, 400);
        await AssertShrinks(Strategy.Decimals(), static value => value > 100, 101m, 400);
    }

    [Fact]
    public async Task PairsOfNumbers()
    {
        var pairs = Strategy.Tuples(Strategy.Integers<int>(), Strategy.Integers<int>());
        await AssertShrinks(pairs, static pair => (long)pair.Item1 + pair.Item2 > 1000, (0, 1001), 200);
        await AssertShrinks(pairs, static pair => pair.Item1 == pair.Item2 && pair.Item1 > 10, (11, 11), 300);
    }

    [Fact]
    public async Task Collections()
    {
        var ints = Strategy.Integers<int>();
        var lists = Strategy.Lists(ints);
        await AssertShrinks(lists, static list => list.Any(value => value >= 1000), [1000], 250);
        await AssertShrinks(lists, static list => list.Sum(value => (long)value) > 1000, [1001], 250);
        await AssertShrinks(lists, static list => list.Distinct().Count() < list.Count, [0, 0], 250);
        await AssertShrinks(Strategy.Strings(maxLength: 100), static text => text.Contains('x'), "x", 250);
        await AssertShrinks(
            Strategy.Integers(0, int.MaxValue).SelectMany(static value => Strategy.Lists(Strategy.Constant(value), minSize: 1)),
            static list => list[0] > 50 && list.Count > 1,
            [51, 51],
            300);
        await AssertShrinks(
            Strategy.Integers(0, 50).SelectMany(count => Strategy.Lists(ints, minSize: count, maxSize: count)),
            static list => list.Any(value => value >= 1000),
            [1000],
            300);
    }

    [Fact]
    public async Task LargeCollections_GetSmallerWithinAFewHundredCalls()
    {
        var calls = 0;

        var failure = await Assert.ThrowsAsync<PropertyFailedException>(() => Property.ForAll(
            Strategy.Lists(Strategy.Integers<int>(), maxSize: 20_000),
            list =>
            {
                calls++;
                if (list.Count >= 3_000)
                {
                    throw new InvalidOperationException($"{list.Count} items, {list.Count(static item => item != 0)} not 0");
                }
            },
            new() { Seed = 1, SaveExamples = false, ExplainFailures = false }));

        Assert.Equal("3000 items, 0 not 0", failure.InnerException!.Message);
        Assert.InRange(calls, 1, 1_000);
    }
}
