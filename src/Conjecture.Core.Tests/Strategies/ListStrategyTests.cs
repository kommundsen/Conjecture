// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Collections.Generic;
using System.Linq;

using Conjecture;

namespace Conjecture.Core.Tests.Strategies;

public class ListStrategyTests
{
    [Fact]
    public void Lists_ProducesListOfCorrectType()
    {
        var strategy = Strategy.Lists(Strategy.Integers<int>());
        Assert.IsType<List<int>>(strategy.Sample());
    }

    [Fact]
    public void Lists_DefaultSizeVariesAcrossSeeds()
    {
        var strategy = Strategy.Lists(Strategy.Integers<int>());
        var samples = strategy.WithSeed(0UL).Sample(200);
        var sizes = samples.Select(l => l.Count).ToHashSet();
        Assert.True(sizes.Count > 5, "List sizes should vary across seeds");
    }

    [Fact]
    public void Lists_DefaultSizeWithinRange()
    {
        var strategy = Strategy.Lists(Strategy.Integers<int>());
        Assert.All(strategy.WithSeed(0UL).Sample(200), l => Assert.InRange(l.Count, 0, 100));
    }

    [Fact]
    public void Lists_RespectsMinSizeAndMaxSize()
    {
        var strategy = Strategy.Lists(Strategy.Integers<int>(), minSize: 3, maxSize: 5);
        Assert.All(strategy.WithSeed(0UL).Sample(100), l => Assert.InRange(l.Count, 3, 5));
    }

    [Fact]
    public void Lists_EmptyListPossibleWhenMinSizeIsZero()
    {
        var strategy = Strategy.Lists(Strategy.Integers<int>(), minSize: 0, maxSize: 10);
        var samples = strategy.WithSeed(0UL).Sample(500);
        Assert.Contains(samples, l => l.Count == 0);
    }

    [Fact]
    public void Lists_DeterministicWithSameSeed()
    {
        var strategy = Strategy.Lists(Strategy.Integers<int>());
        var list1 = strategy.WithSeed(99UL).Sample();
        var list2 = strategy.WithSeed(99UL).Sample();
        Assert.Equal(list1, list2);
    }

    [Fact]
    public void Lists_ElementsComefromInnerStrategy()
    {
        var strategy = Strategy.Lists(Strategy.Integers<int>(min: 7, max: 7), minSize: 5, maxSize: 5);
        var result = strategy.Sample();
        Assert.All(result, x => Assert.Equal(7, x));
    }

    [Fact]
    public void Lists_NoPracticalMaxSize_StaysSmallEnoughToFinish()
    {
        var samples = Strategy.Lists(Strategy.Booleans(), minSize: 1, maxSize: int.MaxValue).WithSeed(1UL).Sample(20);

        Assert.All(samples, static list => Assert.InRange(list.Count, 1, 100_001));
        Assert.All(Strategy.Strings(maxLength: int.MaxValue).WithSeed(1UL).Sample(20), static text => Assert.InRange(text.Length, 0, 100_000));
    }
}
