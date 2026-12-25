// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using Conjecture.Core;
using Conjecture.Time;

namespace Conjecture.Time.Tests;

public class TimeOnlyStrategyTests
{
    [Fact]
    public void TimeOnlys_ValuesAreWithinMinMax()
    {
        TimeOnly min = new(8, 0);
        TimeOnly max = new(18, 0);
        var strategy = Strategy.TimeOnlyValues(min, max);

        var samples = strategy.WithSeed(1UL).Sample(50);

        Assert.All(samples, t =>
        {
            Assert.True(t >= min, $"{t} is before min {min}");
            Assert.True(t <= max, $"{t} is after max {max}");
        });
    }

    [Fact]
    public void NearMidnight_ValuesAreWithin30SecondsOfMidnight()
    {
        var strategy = Strategy.TimeOnlyValues().NearMidnight();
        var threshold = 30 * TimeSpan.TicksPerSecond;

        var samples = strategy.WithSeed(1UL).Sample(50);

        Assert.All(samples, t =>
        {
            var nearStart = t.Ticks <= threshold;
            var nearEnd = t.Ticks >= TimeOnly.MaxValue.Ticks - threshold;
            Assert.True(nearStart || nearEnd, $"{t} is not within 30 seconds of midnight");
        });
    }

    [Fact]
    public void NearNoon_ValuesAreWithin30SecondsOfNoon()
    {
        var strategy = Strategy.TimeOnlyValues().NearNoon();
        TimeOnly noon = new(12, 0, 0);
        var threshold = 30 * TimeSpan.TicksPerSecond;

        var samples = strategy.WithSeed(1UL).Sample(50);

        Assert.All(samples, t =>
        {
            var diff = Math.Abs(t.Ticks - noon.Ticks);
            Assert.True(diff <= threshold, $"{t} is not within 30 seconds of noon");
        });
    }

    [Fact]
    public void NearEndOfDay_ValuesAreWithin30SecondsOfEndOfDay()
    {
        var strategy = Strategy.TimeOnlyValues().NearEndOfDay();
        TimeOnly threshold = new(23, 59, 29);

        var samples = strategy.WithSeed(1UL).Sample(50);

        Assert.All(samples, t =>
            Assert.True(t.Ticks >= threshold.Ticks, $"{t} is not within 30 seconds of end of day"));
    }
}