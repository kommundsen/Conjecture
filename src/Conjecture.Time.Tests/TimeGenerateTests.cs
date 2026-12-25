// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using Conjecture.Core;
using Conjecture.Time;

using Microsoft.Extensions.Time.Testing;

namespace Conjecture.Time.Tests;

public class TimeGenerateExtensionsTests
{
    [Fact]
    public void TimeZones_ReturnsStrategy()
    {
        var strategy = Strategy.TimeZones();

        Assert.NotNull(strategy);
    }

    [Fact]
    public void TimeZones_GeneratesOnlySystemZones()
    {
        var strategy = Strategy.TimeZones();
        var systemZones = TimeZoneInfo.GetSystemTimeZones();
        System.Collections.Generic.HashSet<string> systemIds = [.. systemZones.Select(static z => z.Id)];

        var samples = strategy.WithSeed(1UL).Sample(20);

        Assert.All(samples, z => Assert.Contains(z.Id, systemIds));
    }

    [Fact]
    public void ClockSet_ReturnsArrayOfExactNodeCount()
    {
        var strategy = Strategy.ClockSet(3, TimeSpan.FromSeconds(5));

        var clocks = strategy.WithSeed(1UL).Sample();

        Assert.Equal(3, clocks.Length);
    }

    [Fact]
    public void ClockSet_EachClockIsWithinMaxSkewOfOthers()
    {
        var maxSkew = TimeSpan.FromSeconds(1);
        var strategy = Strategy.ClockSet(3, maxSkew);

        var clocks = strategy.WithSeed(1UL).Sample();

        for (var i = 0; i < clocks.Length; i++)
        {
            for (var j = i + 1; j < clocks.Length; j++)
            {
                var diff = (clocks[i].GetUtcNow() - clocks[j].GetUtcNow()).Duration();
                Assert.True(diff <= maxSkew, $"Clock {i} and clock {j} differ by {diff}, exceeding maxSkew {maxSkew}");
            }
        }
    }

    [Fact]
    public void ClockSet_NodeCountLessThanTwo_ThrowsArgumentOutOfRangeException()
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            static () => Strategy.ClockSet(1, TimeSpan.FromSeconds(1)));
    }

    [Fact]
    public void ClockSet_ClocksAreIndependent()
    {
        var strategy = Strategy.ClockSet(3, TimeSpan.FromSeconds(5));

        var clocks = strategy.WithSeed(1UL).Sample();
        _ = clocks[0].GetUtcNow();
        var before1 = clocks[1].GetUtcNow();
        var before2 = clocks[2].GetUtcNow();

        clocks[0].Advance(TimeSpan.FromMinutes(10));

        Assert.Equal(before1, clocks[1].GetUtcNow());
        Assert.Equal(before2, clocks[2].GetUtcNow());
    }

    [Fact]
    public void ClockSet_EachElementIsFakeTimeProvider()
    {
        var strategy = Strategy.ClockSet(2, TimeSpan.FromSeconds(1));

        var clocks = strategy.WithSeed(1UL).Sample();

        Assert.All(clocks, static c => Assert.IsType<FakeTimeProvider>(c));
    }

    [Fact]
    public void IanaZoneIds_AllValuesHaveIanaIds()
    {
        var strategy = Strategy.IanaZoneIds();

        var samples = strategy.WithSeed(1UL).Sample(20);

        Assert.All(samples, static id => TimeZoneInfo.FindSystemTimeZoneById(id));
    }

    [Fact]
    public void IanaZoneIds_WithPreferDst_AllZonesSupportDst()
    {
        var strategy = Strategy.IanaZoneIds(preferDst: true);

        var samples = strategy.WithSeed(1UL).Sample(20);

        Assert.All(samples, static id =>
        {
            var tz = TimeZoneInfo.FindSystemTimeZoneById(id);
            Assert.True(tz.SupportsDaylightSavingTime, $"Zone '{id}' does not support DST");
        });
    }

    [Fact]
    public void WindowsZoneIds_AllValuesAreWindowsZoneIds()
    {
        var strategy = Strategy.WindowsZoneIds();

        var samples = strategy.WithSeed(1UL).Sample(20);

        Assert.All(samples, static id =>
        {
            var tz = TimeZoneInfo.FindSystemTimeZoneById(id);
            Assert.False(tz.HasIanaId, $"Zone '{id}' has an IANA id, expected a Windows-style id");
        });
    }

    [Fact]
    public void TimeZone_WithPreferDst_AllZonesSupportDst()
    {
        var strategy = Strategy.TimeZone(preferDst: true);

        var samples = strategy.WithSeed(1UL).Sample(20);

        Assert.All(samples, static tz =>
            Assert.True(tz.SupportsDaylightSavingTime, $"Zone '{tz.Id}' does not support DST"));
    }

    [Fact]
    public void IanaZoneIds_ProducesVariety()
    {
        var strategy = Strategy.IanaZoneIds();

        var samples = strategy.WithSeed(1UL).Sample(20);

        System.Collections.Generic.HashSet<string> distinct = [.. samples];
        Assert.True(distinct.Count >= 3, $"Expected at least 3 distinct IANA zone IDs, got {distinct.Count}");
    }
}