// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using Conjecture;
using Conjecture.Internal;

namespace Conjecture.Core.Tests.Internal.Shrinker;

/// <summary>Collections in collections, and values that decide what is drawn after them, with all passes and many seeds.</summary>
public class NestedShrinkingTests
{
    private const int Seeds = 40;

    private static async Task<List<T>> ShrinkWithManySeeds<T>(Strategy<T> strategy, Func<T, bool> fails)
    {
        List<T> smallest = [];
        for (var seed = 1UL; seed <= Seeds; seed++)
        {
            ConjectureSettings settings = new() { Seed = seed, SaveExamples = false, ExplainFailures = false };
            var result = await TestRunner.Run(settings, data =>
            {
                if (fails(strategy.Generate(data)))
                {
                    throw new InvalidOperationException("fails");
                }
            });

            if (!result.Passed)
            {
                Assert.Null(result.ShrinkingError);
                smallest.Add(strategy.Generate(ConjectureData.ForRecord(result.Counterexample!)));
            }
        }

        Assert.NotEmpty(smallest);
        return smallest;
    }

    [Fact]
    public async Task ListOfStrings_ShrinksToOneCharacter()
    {
        var smallest = await ShrinkWithManySeeds(
            Strategy.Lists(Strategy.Strings()), static list => list.Any(static text => text.Contains('a')));

        Assert.All(smallest, static list => Assert.Equal(["a"], list));
    }

    [Fact]
    public async Task ListOfLists_ShrinksToOneNumber()
    {
        var smallest = await ShrinkWithManySeeds(
            Strategy.Lists(Strategy.Lists(Strategy.Integers(0, 1000))), static list => list.Any(static inner => inner.Any(static n => n >= 10)));

        Assert.All(smallest, static list => Assert.Equal([10], Assert.Single(list)));
    }

    [Fact]
    public async Task ListOfListsOfLists_ShrinksToOneNumber()
    {
        var smallest = await ShrinkWithManySeeds(
            Strategy.Lists(Strategy.Lists(Strategy.Lists(Strategy.Integers(0, 1000), maxSize: 4), maxSize: 4), maxSize: 4),
            static list => list.Any(static middle => middle.Any(static inner => inner.Any(static n => n >= 10))));

        Assert.All(smallest, static list => Assert.Equal([10], Assert.Single(Assert.Single(list))));
    }

    [Fact]
    public async Task DictionaryWithStrings_ShrinksToOneEntry()
    {
        var smallest = await ShrinkWithManySeeds(
            Strategy.Dictionaries(Strategy.Strings(), Strategy.Strings()), static map => map.Values.Any(static text => text.Contains('a')));

        Assert.All(smallest, static map => Assert.Equal("a", Assert.Single(map).Value));
    }

    // The keys are between the values that have to move to one entry.
    [Fact]
    public async Task DictionaryWithSumOfValues_ShrinksToOneEntry()
    {
        var smallest = await ShrinkWithManySeeds(
            Strategy.Dictionaries(Strategy.Strings(), Strategy.Integers(0, 100)), static map => map.Values.Sum() > 50);

        Assert.All(smallest, static map => Assert.Equal(51, Assert.Single(map).Value));
    }

    [Fact]
    public async Task NumberDecidesWhetherAnotherIsDrawn_ShrinksToSmallest()
    {
        var strategy = Strategy.Integers(0, 1000).SelectMany(static first =>
            first >= 500 ? Strategy.Integers(0, 1000).Select(second => first + second) : Strategy.Constant(first));

        var smallest = await ShrinkWithManySeeds(strategy, static sum => sum >= 10);

        Assert.All(smallest, static sum => Assert.Equal(10, sum));
    }

    [Fact]
    public async Task ThreeListsOfTheSameSize_ReachTheSmallest()
    {
        var lists = Strategy.Compose(static ctx =>
        {
            var first = ctx.Generate(Strategy.Lists(Strategy.Integers(0, 20), 1, 10));
            var second = ctx.Generate(Strategy.Lists(Strategy.Integers(0, 20), first.Count, first.Count));
            return (First: first, Second: second, Flags: ctx.Generate(Strategy.Lists(Strategy.Booleans(), first.Count, first.Count)));
        });

        for (ulong seed = 1; seed <= 10; seed++)
        {
            var ex = await Assert.ThrowsAsync<PropertyFailedException>(() => Property.ForAll(
                lists,
                static x => !x.First.Zip(x.Second, x.Flags).Any(static row => row.Third && row.First > row.Second),
                new() { Seed = seed, SaveExamples = false },
                TestContext.Current.CancellationToken));

            Assert.Matches(@"\[1\]\D+\[0\]\D+\[true\]", ex.Message);
        }
    }
}
