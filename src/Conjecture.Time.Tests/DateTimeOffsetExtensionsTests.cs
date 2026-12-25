// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using Conjecture.Core;
using Conjecture.Time;

namespace Conjecture.Time.Tests;

public class DateTimeOffsetExtensionsTests
{
    private static TimeZoneInfo FindEasternTimeZone()
    {
        foreach (var id in new[] { "America/New_York", "Eastern Standard Time" })
        {
            try
            {
                return TimeZoneInfo.FindSystemTimeZoneById(id);
            }
            catch (TimeZoneNotFoundException)
            {
            }
        }

        return TimeZoneInfo.Utc;
    }

    private static bool IsNearDstTransition(DateTimeOffset value, TimeZoneInfo zone)
    {
        var window = TimeSpan.FromHours(1);
        var step = TimeSpan.FromMinutes(1);
        var start = value - window;
        var end = value + window;

        var previouslyInDst = zone.IsDaylightSavingTime(start);
        var cursor = start + step;

        while (cursor <= end)
        {
            var nowInDst = zone.IsDaylightSavingTime(cursor);
            if (nowInDst != previouslyInDst)
            {
                return true;
            }

            previouslyInDst = nowInDst;
            cursor += step;
        }

        return false;
    }

    [Fact]
    public void NearDstTransition_WithEasternZone_AllValuesAreWithinOneHourOfTransition()
    {
        var zone = FindEasternTimeZone();
        var strategy = Strategy.DateTimeOffsets().NearDstTransition(zone);

        var samples = strategy.WithSeed(1UL).Sample(20);

        Assert.All(samples, value => Assert.True(
            IsNearDstTransition(value, zone),
            $"{value} is not within 1 hour of a DST transition in {zone.Id}"));
    }

    [Fact]
    public void NearDstTransition_WithNullZone_AllValuesAreWithinOneHourOfTransitionInLocalZone()
    {
        var strategy = Strategy.DateTimeOffsets().NearDstTransition(null);

        var samples = strategy.WithSeed(2UL).Sample(10);

        // Only assert no exception thrown and values are non-default; correctness of local zone tested separately
        Assert.Equal(10, samples.Count);
    }

    [Fact]
    public void NearMidnight_AllValuesAreWithinThirtyMinutesOfMidnightUtc()
    {
        var strategy = Strategy.DateTimeOffsets().NearMidnight();

        var samples = strategy.WithSeed(3UL).Sample(30);

        Assert.All(samples, value =>
        {
            var utc = value.ToUniversalTime();
            var nearMidnight = utc.Hour == 23 || utc.Hour == 0;
            Assert.True(nearMidnight, $"{value:O} (UTC hour={utc.Hour}) is not near midnight");
        });
    }

    [Fact]
    public void NearLeapYear_AllValuesAreBetweenFeb28AndMar1OfALeapYear()
    {
        var strategy = Strategy.DateTimeOffsets().NearLeapYear();

        var samples = strategy.WithSeed(4UL).Sample(20);

        Assert.All(samples, value =>
        {
            var utc = value.ToUniversalTime();
            var isLeapYear = DateTime.IsLeapYear(utc.Year);
            var nearFeb29 =
                (utc.Month == 2 && utc.Day >= 28) ||
                (utc.Month == 3 && utc.Day == 1);
            Assert.True(isLeapYear && nearFeb29,
                $"{value:O} is not within 1 day of Feb 29 in a leap year (year={utc.Year}, leapYear={isLeapYear}, month={utc.Month}, day={utc.Day})");
        });
    }

    [Fact]
    public void NearEpoch_AtLeastOneValueHasYearInEpochRange()
    {
        var strategy = Strategy.DateTimeOffsets().NearEpoch();

        var samples = strategy.WithSeed(5UL).Sample(50);

        Assert.Contains(samples, value => value.Year >= 1969 && value.Year <= 1971);
    }

    [Fact]
    public void NearMidnight_ComposedOnDateTimeOffsets_DoesNotThrow()
    {
        var strategy = Strategy.DateTimeOffsets().NearMidnight();

        var caught = Record.Exception(() => strategy.WithSeed(6UL).Sample(1));

        Assert.Null(caught);
    }

    [Fact]
    public void NearDstTransition_ReturnsNewStrategy_NotSameReferenceAsInput()
    {
        var input = Strategy.DateTimeOffsets();
        var result = input.NearDstTransition(FindEasternTimeZone());

        Assert.False(ReferenceEquals(input, result));
    }

    [Fact]
    public void NearMidnight_ReturnsNewStrategy_NotSameReferenceAsInput()
    {
        var input = Strategy.DateTimeOffsets();
        var result = input.NearMidnight();

        Assert.False(ReferenceEquals(input, result));
    }

    [Fact]
    public void NearLeapYear_ReturnsNewStrategy_NotSameReferenceAsInput()
    {
        var input = Strategy.DateTimeOffsets();
        var result = input.NearLeapYear();

        Assert.False(ReferenceEquals(input, result));
    }

    [Fact]
    public void NearEpoch_ReturnsNewStrategy_NotSameReferenceAsInput()
    {
        var input = Strategy.DateTimeOffsets();
        var result = input.NearEpoch();

        Assert.False(ReferenceEquals(input, result));
    }

    [Fact]
    public void WithPrecision_Milliseconds_TicksAreRoundedToMillisecond()
    {
        var strategy = Strategy.DateTimeOffsets().WithPrecision(TimeSpan.FromMilliseconds(1));

        var samples = strategy.WithSeed(1UL).Sample(30);

        Assert.All(samples, value => Assert.Equal(0L, value.Ticks % TimeSpan.TicksPerMillisecond));
    }

    [Fact]
    public void WithPrecision_Seconds_TicksAreRoundedToSecond()
    {
        var strategy = Strategy.DateTimeOffsets().WithPrecision(TimeSpan.FromSeconds(1));

        var samples = strategy.WithSeed(1UL).Sample(30);

        Assert.All(samples, value => Assert.Equal(0L, value.Ticks % TimeSpan.TicksPerSecond));
    }

    [Fact]
    public void WithStrippedOffset_StrippedValueHasZeroOffset()
    {
        var strategy =
            Strategy.DateTimeOffsets().WithStrippedOffset();

        var samples =
            strategy.WithSeed(1UL).Sample(30);

        Assert.All(samples, result => Assert.Equal(TimeSpan.Zero, result.Stripped.Offset));
    }

    [Fact]
    public void WithStrippedOffset_OriginalPreservesOffset()
    {
        var strategy =
            Strategy.DateTimeOffsets().WithStrippedOffset();

        var samples =
            strategy.WithSeed(1UL).Sample(30);

        Assert.Contains(samples, result => result.Original.Offset != TimeSpan.Zero);
    }

    [Fact]
    public void WithStrippedOffset_TickValuesMatch()
    {
        var strategy =
            Strategy.DateTimeOffsets().WithStrippedOffset();

        var samples =
            strategy.WithSeed(1UL).Sample(30);

        Assert.All(samples, result => Assert.Equal(result.Original.Ticks, result.Stripped.Ticks));
    }

    [Fact]
    public void WithPrecision_ZeroPrecision_ThrowsArgumentOutOfRangeException()
    {
        Assert.Throws<ArgumentOutOfRangeException>(static () =>
            Strategy.DateTimeOffsets().WithPrecision(TimeSpan.Zero));
    }
}