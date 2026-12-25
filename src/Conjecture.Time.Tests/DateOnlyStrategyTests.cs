// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using Conjecture.Core;
using Conjecture.Time;

namespace Conjecture.Time.Tests;

public class DateOnlyStrategyTests
{
    [Fact]
    public void DateOnlys_ValuesAreWithinMinMax()
    {
        DateOnly min = new(2020, 1, 1);
        DateOnly max = new(2025, 12, 31);
        var strategy = Strategy.DateOnlyValues(min, max);

        var samples = strategy.WithSeed(1UL).Sample(50);

        Assert.All(samples, d =>
        {
            Assert.True(d >= min, $"{d} is before min {min}");
            Assert.True(d <= max, $"{d} is after max {max}");
        });
    }

    [Fact]
    public void NearMonthBoundary_ValuesAreOnLastOrFirstDay()
    {
        var strategy = Strategy.DateOnlyValues().NearMonthBoundary();

        var samples = strategy.WithSeed(1UL).Sample(50);

        Assert.All(samples, d =>
        {
            var isFirst = d.Day == 1;
            var isLast = d.Day == DateTime.DaysInMonth(d.Year, d.Month);
            Assert.True(isFirst || isLast, $"{d} is not a first or last day of the month");
        });
    }

    [Fact]
    public void NearLeapDay_ValuesAreWithinOneDayOfFeb29()
    {
        var strategy = Strategy.DateOnlyValues().NearLeapDay();

        var samples = strategy.WithSeed(1UL).Sample(50);

        Assert.All(samples, d =>
        {
            var sampleDt = d.ToDateTime(TimeOnly.MinValue);
            var minDistance = FindMinDistanceToLeapDay(sampleDt);
            Assert.True(minDistance <= 1.0, $"{d} is {minDistance} days from the nearest Feb 29");
        });
    }

    private static double FindMinDistanceToLeapDay(DateTime dt)
    {
        var minDays = double.MaxValue;
        var startYear = dt.Year - 4;
        var endYear = dt.Year + 4;

        for (var y = startYear; y <= endYear; y++)
        {
            if (DateTime.IsLeapYear(y))
            {
                DateTime leapDay = new(y, 2, 29);
                var diff = Math.Abs((dt - leapDay).TotalDays);
                if (diff < minDays)
                {
                    minDays = diff;
                }
            }
        }

        return minDays;
    }
}