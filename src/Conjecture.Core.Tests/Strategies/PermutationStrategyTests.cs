// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using Conjecture;
using Conjecture.Internal;

namespace Conjecture.Core.Tests.Strategies;

public class PermutationStrategyTests
{
    [Fact]
    public void Permutations_KeepAllValues()
    {
        int[] values = [3, 1, 2, 1, 5];

        Assert.All(Strategy.Permutations(values).WithSeed(1).Sample(200), shuffled => Assert.Equal(values.Order(), shuffled.Order()));
        Assert.Equal([3, 1, 2, 1, 5], values);
    }

    [Fact]
    public void Permutations_GiveEveryOrderAboutAsOften()
    {
        var counts = Strategy.Permutations([1, 2, 3, 4]).WithSeed(1).Sample(24_000).CountBy(string.Concat).ToDictionary();

        Assert.Equal(24, counts.Count);

        // The given order and the opposite one come more often on purpose.
        Assert.All(counts.Where(pair => pair.Key is not ("1234" or "4321")), pair => Assert.InRange(pair.Value, 700, 1050));
        Assert.InRange(counts["1234"], 2100, 2700);
        Assert.InRange(counts["4321"], 2100, 2700);
    }

    [Fact]
    public void Permutations_OfManyValues_IncludeBothKnownOrders()
    {
        var values = Enumerable.Range(0, 51).ToArray();

        var orders = Strategy.Permutations(values).WithSeed(1).Sample(100);

        Assert.Contains(orders, order => order.SequenceEqual(values));
        Assert.Contains(orders, order => order.SequenceEqual(values.Reverse()));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void Permutations_OfNoneOrOne_GiveTheSame(int count)
    {
        var values = Enumerable.Range(0, count).ToArray();

        Assert.All(Strategy.Permutations(values).WithSeed(1).Sample(10), order => Assert.Equal(values, order));
    }

    [Fact]
    public async Task Permutations_ThatAlwaysFail_ShrinkToTheGivenOrder()
    {
        Assert.All(await Shrunk.Values(Strategy.Permutations([1, 2, 3, 4, 5, 6]), _ => false), order => Assert.Equal([1, 2, 3, 4, 5, 6], order));
    }

    [Theory]
    [InlineData(5, 2)]
    [InlineData(6, 1)]
    [InlineData(4, 3)]
    public async Task Permutations_WrongOrderOfTwo_ShrinkToOneMovedValue(int first, int second)
    {
        var shrunk = await Shrunk.Values(Strategy.Permutations([1, 2, 3, 4, 5, 6]), order => order.IndexOf(second) < order.IndexOf(first));

        Assert.All(shrunk, order => Assert.Contains(order, value => order.Where(other => other != value).Order().SequenceEqual(order.Where(other => other != value))));
    }

    [Fact]
    public void Permutations_LaterChangeOfTheList_IsIgnored()
    {
        List<int> values = [1, 2, 3];
        var strategy = Strategy.Permutations(values);
        values.Clear();

        Assert.Equal(3, strategy.Sample().Length);
    }

    [Fact]
    public void Permutations_Null_Throws()
    {
        Assert.Throws<ArgumentNullException>(() => Strategy.Permutations<int>(null!));
    }
}
