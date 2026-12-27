// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using Conjecture.Internal;

namespace Conjecture.Core.Tests.Strategies.Time;

/// <summary>The limits of a strategy hold for the methods that move its values near an edge case.</summary>
public sealed class NearLimitsTests
{
    private static readonly Strategy<DateOnly> Dates = Strategy.DateOnlyValues(new(2023, 3, 2), new(2025, 1, 31));
    private static readonly Strategy<DateTimeOffset> Period = Strategy.DateTimeOffsets(Utc(2023, 3, 2), Utc(2038, 1, 19).AddMinutes(20));

    [Fact]
    public void NearLeapDay_OnlyGivesTheOneWithinTheLimits()
    {
        DateOnly[] expected = [new(2024, 2, 28), new(2024, 2, 29), new(2024, 3, 1)];

        Assert.Equal(expected, Dates.NearLeapDay().WithSeed(1).Sample(100).Distinct().Order());
    }

    [Fact]
    public void NearLeapDay_LimitNextToIt_GivesTheDaysThatFit()
    {
        var strategy = Strategy.DateOnlyValues(new(2024, 3, 1), new(2024, 12, 31)).NearLeapDay();

        Assert.All(strategy.WithSeed(1).Sample(50), static date => Assert.Equal(new(2024, 3, 1), date));
    }

    [Fact]
    public void NearMonthBoundary_StaysWithinTheLimits()
    {
        var dates = Dates.NearMonthBoundary().WithSeed(1).Sample(300);

        Assert.All(dates, static date => Assert.InRange(date, new(2023, 3, 2), new(2025, 1, 31)));
        Assert.Contains(new(2023, 3, 31), dates);
        Assert.Contains(new(2025, 1, 31), dates);
    }

    [Theory]
    [InlineData("midnight")]
    [InlineData("leap day")]
    [InlineData("epoch")]
    [InlineData("zone")]
    [InlineData("any zone")]
    public void DateTimeOffsets_StayWithinTheLimits(string name)
    {
        var strategy = name switch
        {
            "midnight" => Period.NearMidnight(),
            "leap day" => Period.NearLeapDay(),
            "epoch" => Period.NearEpoch(),
            "zone" => Period.NearDstTransition(TimeZoneInfo.FindSystemTimeZoneById("Europe/Oslo")),
            _ => Period.NearDstTransition(),
        };

        Assert.All(
            strategy.WithSeed(1).Sample(300), static value => Assert.InRange(value, Utc(2023, 3, 2), Utc(2038, 1, 19).AddMinutes(20)));
    }

    [Fact]
    public void NearDstTransition_LimitsOutsideTheUsualYears_FindsTheChangesThere()
    {
        var zone = TimeZoneInfo.FindSystemTimeZoneById("Europe/Oslo");
        DateTimeOffset change = new(2015, 3, 29, 1, 0, 0, TimeSpan.Zero);

        var values = Strategy.DateTimeOffsets(Utc(2015, 1, 1), Utc(2015, 6, 1)).NearDstTransition(zone).WithSeed(1).Sample(50);

        Assert.All(values, value => Assert.InRange(value, change.AddHours(-1), change.AddHours(1)));
    }

    [Fact]
    public void NearDstTransition_ZoneWithoutChanges_KeepsTheValues()
    {
        var values = Period.NearDstTransition(TimeZoneInfo.Utc).WithSeed(1).Sample(50);

        Assert.Equal(Period.WithSeed(1).Sample(50), values);
    }

    [Fact]
    public void TimeOnlyValues_StayWithinTheLimits()
    {
        var strategy = Strategy.TimeOnlyValues(new(12, 0, 10), new(23, 59, 40));

        Assert.All(strategy.NearNoon().WithSeed(1).Sample(100), static time => Assert.InRange(time, new(12, 0, 10), new(12, 0, 30)));
        Assert.All(strategy.NearMidnight().WithSeed(1).Sample(100), static time => Assert.InRange(time, new(23, 59, 30), new(23, 59, 40)));
        Assert.All(strategy.NearEndOfDay().WithSeed(1).Sample(100), static time => Assert.InRange(time, new(23, 59, 30), new(23, 59, 40)));
    }

    [Fact]
    public void NothingNearWithinTheLimits_Throws()
    {
        var office = Strategy.TimeOnlyValues(new(9, 0), new(11, 0));
        var year = Strategy.DateTimeOffsets(Utc(2026, 7, 1), Utc(2026, 7, 2));

        var ex = Assert.Throws<ArgumentException>(office.NearMidnight);
        Assert.StartsWith("No value from 09:00:00.0000000 to 11:00:00.0000000 is near midnight.", ex.Message);
        Assert.Throws<ArgumentException>(office.NearNoon);
        Assert.Throws<ArgumentException>(office.NearEndOfDay);
        Assert.Throws<ArgumentException>(() => Strategy.DateOnlyValues(new(2026, 1, 2), new(2026, 1, 30)).NearMonthBoundary());
        Assert.Throws<ArgumentException>(year.NearLeapDay);
        Assert.Throws<ArgumentException>(year.NearEpoch);
        Assert.Throws<ArgumentException>(() => year.NearDstTransition());
    }

    [Fact]
    public void WhereAndWithLabel_KeepTheLimits()
    {
        var strategy = Dates.Where(static date => date.Day > 3).WithLabel("day").NearLeapDay();

        Assert.All(strategy.WithSeed(1).Sample(50), static date => Assert.Equal(2024, date.Year));
    }

    [Fact]
    public void WithoutKnownLimits_MovesToTheClosest()
    {
        DateOnly[] starts = [new(2019, 5, 5), new(2023, 1, 1), new(2031, 8, 8)];

        var years = Strategy.ElementOf(starts).NearLeapDay().WithSeed(1).Sample(100).Select(static date => date.Year).Distinct().Order();

        Assert.Equal([2020, 2024, 2032], years);
    }

    [Fact]
    public void DateTimeOffsets_LimitsWithAnOffset_Hold()
    {
        DateTimeOffset min = new(2026, 1, 1, 0, 0, 0, TimeSpan.FromHours(2));
        var max = min.AddHours(1);

        Assert.All(Strategy.DateTimeOffsets(min, max).WithSeed(1).Sample(100), value => Assert.InRange(value, min, max));
    }

    [Theory]
    [InlineData(10, 15, new[] { 10L, 11, 12, 13, 14, 15 })]
    [InlineData(-5, 1, new[] { 0L, 1 })]
    public void Midnights_AreInOrder(int firstDay, int lastDay, long[] expected)
    {
        var midnights = Moments.Midnights(firstDay * TimeSpan.TicksPerDay, lastDay * TimeSpan.TicksPerDay);

        Assert.Equal(expected, midnights.Select(static ticks => ticks / TimeSpan.TicksPerDay));
    }

    private static DateTimeOffset Utc(int year, int month, int day)
    {
        return new(year, month, day, 0, 0, 0, TimeSpan.Zero);
    }
}
