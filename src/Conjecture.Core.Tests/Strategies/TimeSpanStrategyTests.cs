// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using Conjecture.Core;
using Conjecture.Core.Internal;

namespace Conjecture.Core.Tests.Strategies;

public class TimeSpanStrategyTests
{
    private static ConjectureData MakeData(ulong seed = 42UL) =>
        ConjectureData.ForGeneration(new SplittableRandom(seed));

    [Fact]
    public void TimeSpans_BoundedRange_ReturnsInRange()
    {
        var min = TimeSpan.FromSeconds(-3600);
        var max = TimeSpan.FromSeconds(3600);
        var strategy = Strategy.TimeSpans(min, max);
        var data = MakeData();

        for (var i = 0; i < 1000; i++)
        {
            var value = strategy.Generate(data);
            Assert.InRange(value, min, max);
        }
    }

    [Fact]
    public void TimeSpans_DefaultRange_DoesNotThrow()
    {
        var strategy = Strategy.TimeSpans();
        var data = MakeData();

        for (var i = 0; i < 100; i++)
        {
            _ = strategy.Generate(data);
        }
    }

    [Fact]
    public void TimeSpans_MinEqualsMax_ReturnsConstant()
    {
        var t = TimeSpan.FromMinutes(90);
        var strategy = Strategy.TimeSpans(t, t);
        var data = MakeData();

        for (var i = 0; i < 20; i++)
        {
            Assert.Equal(t, strategy.Generate(data));
        }
    }

    [Fact]
    public void TimeSpans_MinGreaterThanMax_Throws()
    {
        var big = TimeSpan.FromHours(10);
        var small = TimeSpan.FromHours(1);

        Assert.Throws<ArgumentOutOfRangeException>(() => Strategy.TimeSpans(big, small));
    }
}