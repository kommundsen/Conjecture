// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using Conjecture;
using Conjecture.Internal;

namespace Conjecture.Core.Tests.Strategies;

public class TimeOnlyStrategyTests
{
    private static ConjectureData MakeData(ulong seed = 42UL) =>
        ConjectureData.ForGeneration(new SplittableRandom(seed));

    [Fact]
    public void TimeOnlys_BoundedRange_ReturnsInRange()
    {
        TimeOnly min = new(6, 0, 0);
        TimeOnly max = new(18, 0, 0);
        var strategy = Strategy.TimeOnlys(min, max);
        var data = MakeData();

        for (var i = 0; i < 1000; i++)
        {
            var value = strategy.Generate(data);
            Assert.InRange(value, min, max);
        }
    }

    [Fact]
    public void TimeOnlys_DefaultRange_DoesNotThrow()
    {
        var strategy = Strategy.TimeOnlys();
        var data = MakeData();

        for (var i = 0; i < 100; i++)
        {
            _ = strategy.Generate(data);
        }
    }

    [Fact]
    public void TimeOnlys_MinEqualsMax_ReturnsConstant()
    {
        TimeOnly t = new(14, 30, 0);
        var strategy = Strategy.TimeOnlys(t, t);
        var data = MakeData();

        for (var i = 0; i < 20; i++)
        {
            Assert.Equal(t, strategy.Generate(data));
        }
    }

    [Fact]
    public void TimeOnlys_MinGreaterThanMax_Throws()
    {
        TimeOnly later = new(20, 0, 0);
        TimeOnly earlier = new(8, 0, 0);

        Assert.Throws<ArgumentOutOfRangeException>(() => Strategy.TimeOnlys(later, earlier));
    }
}