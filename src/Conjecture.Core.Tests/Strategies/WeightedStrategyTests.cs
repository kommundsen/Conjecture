// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using Conjecture;
using Conjecture.Internal;

namespace Conjecture.Core.Tests.Strategies;

public class WeightedStrategyTests
{
    [Fact]
    public void OneOf_Weights_DecideHowOftenEachIsPicked()
    {
        var strategy = Strategy.OneOf((9, Strategy.Constant("often")), (1, Strategy.Constant("rarely")));

        var rare = strategy.WithSeed(1).Sample(10_000).Count(value => value == "rarely");

        Assert.InRange(rare, 850, 1150);
    }

    [Fact]
    public void OneOf_LargestWeights_PicksBoth()
    {
        var strategy = Strategy.OneOf((int.MaxValue, Strategy.Constant(1)), (int.MaxValue, Strategy.Constant(2)));

        Assert.Equal([1, 2], strategy.WithSeed(1).Sample(100).Distinct().Order());
    }

    [Fact]
    public async Task OneOf_Weights_ShrinkToTheFirstOneThatFails()
    {
        var strategy = Strategy.OneOf((1, Strategy.Constant("a")), (5, Strategy.Constant("b")), (100, Strategy.Constant("c")));

        Assert.All(await Shrunk.Values(strategy, value => value == "a"), value => Assert.Equal("b", value));
    }

    [Fact]
    public void OneOf_InAList_KeepsTheWeights()
    {
        // Lists repeat some of their elements, which must not turn off the weights of the others.
        var lists = Strategy.Lists(Strategy.OneOf((99, Strategy.Constant(0)), (1, Strategy.Constant(1))), minSize: 100);

        var rare = lists.WithSeed(1).Sample(200).Sum(list => list.Count(value => value == 1));

        Assert.InRange(rare, 100, 350);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void OneOf_WeightBelowOne_Throws(int weight)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Strategy.OneOf((1, Strategy.Constant(1)), (weight, Strategy.Constant(2))));
    }

    [Fact]
    public void OneOf_NullStrategy_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => Strategy.OneOf((1, (Strategy<int>)null!)));
    }

    [Fact]
    public void OneOf_NoChoices_Throws()
    {
        Assert.Throws<ArgumentException>(() => Strategy.OneOf(Array.Empty<(int, Strategy<int>)>()));
    }
}
