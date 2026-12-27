// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using Conjecture.Internal;

namespace Conjecture.Core.Tests.Internal;

public class PeriodEndTests
{
    private const long Hour = TimeSpan.TicksPerHour;

    [Fact]
    public void EndOf_StartAndDuration_IsNeverAfterTheirSum()
    {
        var ends = Ends(new(0, DrawnKind.Moment, 100 * Hour), new(1, DrawnKind.Duration, 3 * Hour));

        Assert.All(ends, static end => Assert.InRange(end!.Value, (100 * Hour) + 1, 103 * Hour));
        Assert.InRange(ends.Count(static end => end == 103 * Hour), 600, 900);
    }

    [Fact]
    public void EndOf_DateAndDays_IsSometimesOffByOne()
    {
        var ends = Ends(new(0, DrawnKind.Day, 1000), new(1, DrawnKind.Count, 7));

        Assert.All(ends, static end => Assert.InRange(end!.Value, 1001, 1008));
        Assert.Contains(1006, ends);
        Assert.Contains(1008, ends);
        Assert.InRange(ends.Count(static end => end == 1007), 500, 800);
    }

    [Fact]
    public void EndOf_TimeAndInteger_CountsCommonUnits()
    {
        var ends = Ends(new(0, DrawnKind.Moment, 0), new(1, DrawnKind.Count, 20));

        long[] units = [TimeSpan.TicksPerSecond, TimeSpan.TicksPerMinute, Hour, TimeSpan.TicksPerDay];
        Assert.All(units, unit => Assert.Contains(20 * unit, ends));
    }

    [Fact]
    public void EndOf_TwoMoments_IsTheLaterOne()
    {
        Assert.All(Ends(new(0, DrawnKind.Moment, 5), new(1, DrawnKind.Moment, 9)), static end => Assert.Equal(9, end));
        Assert.All(Ends(new(0, DrawnKind.Moment, 9), new(1, DrawnKind.Moment, 5)), Assert.Null);
    }

    [Theory]
    [InlineData(DrawnKind.Moment, 5, DrawnKind.Duration, 0)]
    [InlineData(DrawnKind.Moment, 5, DrawnKind.Duration, -3)]
    [InlineData(DrawnKind.Moment, 5, DrawnKind.Count, long.MinValue)]
    [InlineData(DrawnKind.Moment, 5, DrawnKind.Count, long.MaxValue)]
    [InlineData(DrawnKind.Day, 5, DrawnKind.Duration, 3)]
    [InlineData(DrawnKind.Count, 5, DrawnKind.Day, 3)]
    public void EndOf_NoPeriod_IsNull(object startKind, long start, object otherKind, long other)
    {
        Assert.All(Ends(new(0, (DrawnKind)startKind, start), new(1, (DrawnKind)otherKind, other)), Assert.Null);
    }

    [Fact]
    public void EndOf_LargeNumbers_DoesNotOverflow()
    {
        Assert.All(
            Ends(new(0, DrawnKind.Count, long.MaxValue - 1), new(1, DrawnKind.Count, long.MaxValue - 1)),
            static end => Assert.True(end is null or > long.MaxValue - 2));
    }

    private static List<long?> Ends(DrawnNumber start, DrawnNumber other)
    {
        SplittableRandom random = new(1);
        return [.. Enumerable.Range(0, 1000).Select(_ => EdgeCases.EndOf(random, start, other))];
    }
}