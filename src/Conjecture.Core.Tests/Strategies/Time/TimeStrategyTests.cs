// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using Conjecture.Internal;

using Microsoft.Extensions.Time.Testing;

namespace Conjecture.Core.Tests.Strategies;

public class TimeStrategyTests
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
    public void SkewedClocks_ReturnsArrayOfExactCount()
    {
        var strategy = Strategy.SkewedClocks(3, TimeSpan.FromSeconds(5), CreateClock);

        var clocks = strategy.WithSeed(1UL).Sample();

        Assert.Equal(3, clocks.Length);
    }

    [Fact]
    public void SkewedClocks_EachClockIsWithinMaxSkewOfOthers()
    {
        var maxSkew = TimeSpan.FromSeconds(1);
        var strategy = Strategy.SkewedClocks(3, maxSkew, CreateClock);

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
    public void SkewedClocks_CountLessThanTwo_ThrowsArgumentOutOfRangeException()
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            static () => Strategy.SkewedClocks(1, TimeSpan.FromSeconds(1), CreateClock));
    }

    [Fact]
    public void SkewedClocks_ClocksAreIndependent()
    {
        var strategy = Strategy.SkewedClocks(3, TimeSpan.FromSeconds(5), CreateClock);

        var clocks = strategy.WithSeed(1UL).Sample();
        _ = clocks[0].GetUtcNow();
        var before1 = clocks[1].GetUtcNow();
        var before2 = clocks[2].GetUtcNow();

        clocks[0].Advance(TimeSpan.FromMinutes(10));

        Assert.Equal(before1, clocks[1].GetUtcNow());
        Assert.Equal(before2, clocks[2].GetUtcNow());
    }

    [Fact]
    public void SkewedClocks_SameSeed_GivesTheSameClocks()
    {
        var strategy = Strategy.SkewedClocks(3, TimeSpan.FromMinutes(1), CreateClock).WithSeed(1UL);

        var first = strategy.Sample().Select(static clock => clock.GetUtcNow());
        var second = strategy.Sample().Select(static clock => clock.GetUtcNow());

        Assert.Equal(first, second);
    }

    [Fact]
    public void TimeZones_FirstZone_IsUtc()
    {
        Assert.Equal(TimeZoneInfo.Utc.Id, TimeZoneData.Zones[0].Id);
    }

    [Fact]
    public void IanaTimeZoneIds_AllValuesHaveIanaIds()
    {
        var strategy = Strategy.IanaTimeZoneIds();

        var samples = strategy.WithSeed(1UL).Sample(20);

        Assert.All(samples, static id => TimeZoneInfo.FindSystemTimeZoneById(id));
    }

    [Fact]
    public void IanaTimeZoneIds_WithPreferDst_AllZonesSupportDst()
    {
        var strategy = Strategy.IanaTimeZoneIds(preferDst: true);

        var samples = strategy.WithSeed(1UL).Sample(20);

        Assert.All(samples, static id =>
        {
            var tz = TimeZoneInfo.FindSystemTimeZoneById(id);
            Assert.True(tz.SupportsDaylightSavingTime, $"Zone '{id}' does not support DST");
        });
    }

    [Fact]
    public void WindowsTimeZoneIds_AllValuesAreWindowsTimeZoneIds()
    {
        var strategy = Strategy.WindowsTimeZoneIds();

        var samples = strategy.WithSeed(1UL).Sample(20);

        Assert.All(samples, static id =>
        {
            var tz = TimeZoneInfo.FindSystemTimeZoneById(id);
            Assert.False(tz.HasIanaId, $"Zone '{id}' has an IANA id, expected a Windows-style id");
        });
    }

    [Fact]
    public void TimeZones_WithPreferDst_AllZonesSupportDst()
    {
        var strategy = Strategy.TimeZones(preferDst: true);

        var samples = strategy.WithSeed(1UL).Sample(20);

        Assert.All(samples, static tz =>
            Assert.True(tz.SupportsDaylightSavingTime, $"Zone '{tz.Id}' does not support DST"));
    }

    [Fact]
    public void IanaTimeZoneIds_ProducesVariety()
    {
        var strategy = Strategy.IanaTimeZoneIds();

        var samples = strategy.WithSeed(1UL).Sample(20);

        System.Collections.Generic.HashSet<string> distinct = [.. samples];
        Assert.True(distinct.Count >= 3, $"Expected at least 3 distinct IANA zone IDs, got {distinct.Count}");
    }

    [Fact]
    public void ZoneTransitions_NewYork_ChangesOffsetTwiceAYear()
    {
        var newYork = TimeZoneInfo.FindSystemTimeZoneById("America/New_York");

        var transitions = ZoneTransitions.Of(newYork);

        Assert.Equal(20, transitions.Length);
        Assert.Contains(new DateTimeOffset(2025, 3, 9, 7, 0, 0, TimeSpan.Zero), transitions);
        Assert.Contains(new DateTimeOffset(2025, 11, 2, 6, 0, 0, TimeSpan.Zero), transitions);
    }

    [Fact]
    public void ZoneTransitions_Utc_IsEmpty()
    {
        Assert.Empty(ZoneTransitions.Of(TimeZoneInfo.Utc));
    }

    private static FakeTimeProvider CreateClock(DateTimeOffset start)
    {
        return new(start);
    }
}
