// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using Conjecture;
using Conjecture.Internal;

namespace Conjecture.Core.Tests.Strategies;

public class OneOfStrategyTests
{
    private static ConjectureData MakeData(ulong seed = 42UL) =>
        ConjectureData.ForGeneration(new SplittableRandom(seed));

    [Fact]
    public void OneOf_ReturnsOnlyValuesFromSuppliedStrategies()
    {
        var strategy = Strategy.OneOf(Strategy.Constant(1), Strategy.Constant(2));
        var data = MakeData();

        for (var i = 0; i < 50; i++)
        {
            var value = strategy.Generate(data);
            Assert.True(value == 1 || value == 2, $"Unexpected value: {value}");
        }
    }

    [Fact]
    public void OneOf_CoversAllBranchesOverManyDraws()
    {
        var strategy = Strategy.OneOf(Strategy.Constant(1), Strategy.Constant(2), Strategy.Constant(3));
        var data = MakeData();
        var seen = new HashSet<int>();

        for (var i = 0; i < 1000; i++)
        {
            seen.Add(strategy.Generate(data));
        }

        Assert.Contains(1, seen);
        Assert.Contains(2, seen);
        Assert.Contains(3, seen);
    }

    [Fact]
    public void OneOf_SingleStrategy_DelegatesDirectly()
    {
        var strategy = Strategy.OneOf(Strategy.Constant(42));
        var data = MakeData();

        for (var i = 0; i < 10; i++)
        {
            Assert.Equal(42, strategy.Generate(data));
        }
    }

    [Fact]
    public void OneOf_EmptyArray_ThrowsArgumentException()
    {
        Assert.Throws<ArgumentException>(() => Strategy.OneOf<int>());
    }

    [Fact]
    public void OneOf_SpanOverload_ReturnsOnlyValuesFromSuppliedStrategies()
    {
        var strategy = Strategy.OneOf(Strategy.Constant(1), Strategy.Constant(2));
        var data = MakeData();

        for (var i = 0; i < 50; i++)
        {
            var value = strategy.Generate(data);
            Assert.True(value == 1 || value == 2, $"Unexpected value: {value}");
        }
    }

    [Fact]
    public void OneOf_SpanOverload_ThreeArgs_CoversAllBranches()
    {
        var strategy = Strategy.OneOf(Strategy.Constant(1), Strategy.Constant(2), Strategy.Constant(3));
        var data = MakeData();
        HashSet<int> seen = [];

        for (var i = 0; i < 1000; i++)
        {
            seen.Add(strategy.Generate(data));
        }

        Assert.Contains(1, seen);
        Assert.Contains(2, seen);
        Assert.Contains(3, seen);
    }

    [Fact]
    public void OneOf_SpanOverload_SixArgs_CoversAllBranches()
    {
        var strategy = Strategy.OneOf(
            Strategy.Constant(1),
            Strategy.Constant(2),
            Strategy.Constant(3),
            Strategy.Constant(4),
            Strategy.Constant(5),
            Strategy.Constant(6));
        var data = MakeData();
        HashSet<int> seen = [];

        for (var i = 0; i < 1000; i++)
        {
            seen.Add(strategy.Generate(data));
        }

        for (var expected = 1; expected <= 6; expected++)
        {
            Assert.Contains(expected, seen);
        }
    }

    [Fact]
    public void OneOf_SpanOverload_EmptySpan_ThrowsArgumentException()
    {
        var span = ReadOnlySpan<Strategy<int>>.Empty;
        var threw = false;
        try
        {
            Strategy.OneOf(span);
        }
        catch (ArgumentException)
        {
            threw = true;
        }
        Assert.True(threw, "Expected ArgumentException for empty span.");
    }
}