// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using Conjecture;
using Conjecture.Internal;

namespace Conjecture.Core.Tests.Strategies;

public class SubsetStrategyTests
{
    private static readonly char[] Letters = [.. "abcdef"];

    [Fact]
    public void Subsets_KeepTheOrderAndNeverRepeatAValue()
    {
        Assert.All(Strategy.Subsets(Letters).WithSeed(1).Sample(500), subset =>
        {
            Assert.Equal(subset.Order(), subset);
            Assert.Equal(subset.Distinct(), subset);
        });
    }

    [Fact]
    public void Subsets_HaveEverySizeWithinTheLimits()
    {
        var sizes = Strategy.Subsets(Letters, minSize: 2, maxSize: 4).WithSeed(1).Sample(500).Select(subset => subset.Length);

        Assert.Equal([2, 3, 4], sizes.Distinct().Order());
    }

    [Fact]
    public void Subsets_OfManyValues_IncludeNoneAndAll()
    {
        var sizes = Strategy.Subsets([.. Enumerable.Range(0, 100)]).WithSeed(1).Sample(200).Select(subset => subset.Length).ToHashSet();

        Assert.Contains(0, sizes);
        Assert.Contains(100, sizes);
    }

    [Fact]
    public void Subsets_IncludeEachValueAboutAsOften()
    {
        var counts = Strategy.Subsets(Letters, 2, 2).WithSeed(1).Sample(9_000).SelectMany(subset => subset).CountBy(letter => letter);

        Assert.All(counts, pair => Assert.InRange(pair.Value, 2_800, 3_200));
    }

    [Fact]
    public async Task Subsets_WithOneBadValue_ShrinkToThatValue()
    {
        Assert.All(await Shrunk.Values(Strategy.Subsets(Letters), subset => !subset.Contains('d')), subset => Assert.Equal("d", string.Concat(subset)));
    }

    [Fact]
    public async Task Subsets_WithTwoBadValues_ShrinkToThoseValues()
    {
        Assert.All(
            await Shrunk.Values(Strategy.Subsets(Letters), subset => !(subset.Contains('b') && subset.Contains('e'))),
            subset => Assert.Equal("be", string.Concat(subset)));
    }

    [Fact]
    public async Task Subsets_WithTooManyValues_ShrinkToTheFirstOnes()
    {
        Assert.All(await Shrunk.Values(Strategy.Subsets(Letters), subset => subset.Length < 3), subset => Assert.Equal("abc", string.Concat(subset)));
    }

    [Fact]
    public async Task Subsets_WithAMinimumSize_ShrinkToTheBadValueAndTheFirstOnes()
    {
        Assert.All(
            await Shrunk.Values(Strategy.Subsets(Letters, minSize: 3), subset => !subset.Contains('e')),
            subset => Assert.Equal("abe", string.Concat(subset)));
    }

    [Fact]
    public async Task Subsets_WithAMaximumSize_ShrinkToTheBadValue()
    {
        Assert.All(
            await Shrunk.Values(Strategy.Subsets(Letters, maxSize: 2), subset => !subset.Contains('d')),
            subset => Assert.Equal("d", string.Concat(subset)));
    }

    [Fact]
    public void Subsets_InAList_StayWithinTheLimits()
    {
        var lists = Strategy.Lists(Strategy.Subsets(Letters, 1, 2), minSize: 5).WithSeed(1).Sample(200);

        Assert.All(lists.SelectMany(list => list), subset => Assert.InRange(subset.Length, 1, 2));
    }

    [Fact]
    public void Subsets_OfNothing_AreEmpty()
    {
        Assert.Empty(Strategy.Subsets(Array.Empty<int>()).Sample());
    }

    [Theory]
    [InlineData(-1, 2, "minSize")]
    [InlineData(7, null, "minSize")]
    [InlineData(0, 7, "maxSize")]
    [InlineData(3, 2, "minSize")]
    [InlineData(0, -1, "minSize")]
    public void Subsets_WrongLimits_Throw(int minSize, int? maxSize, string name)
    {
        var error = Assert.Throws<ArgumentOutOfRangeException>(() => Strategy.Subsets(Letters, minSize, maxSize));
        Assert.Equal(name, error.ParamName);
    }

    [Fact]
    public void Subsets_Null_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => Strategy.Subsets<int>(null!));
    }
}
