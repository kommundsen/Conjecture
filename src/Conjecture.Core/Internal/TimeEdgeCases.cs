// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

namespace Conjecture.Internal;

/// <summary>Chooses dates, times and durations that break code more often than others. All of them are in ticks.</summary>
internal static class TimeEdgeCases
{
    private static readonly long[] Units =
    [
        TimeSpan.TicksPerDay, TimeSpan.TicksPerHour, TimeSpan.TicksPerMinute, TimeSpan.TicksPerSecond, TimeSpan.TicksPerMillisecond,
    ];

    private static readonly long[] WellKnownMoments =
    [
        DateTime.UnixEpoch.Ticks,
        new DateTime(2000, 1, 1).Ticks,

        // The last second that fits in a 32-bit Unix time.
        new DateTime(2038, 1, 19, 3, 14, 7).Ticks,
    ];

    /// <summary>A limit, midnight, the start or end of a month or year, a leap day, or a time without smaller units.</summary>
    internal static long? Moment(IRandom random, long min, long max)
    {
        return random.Below(16) switch
        {
            < 3 => Limit(random, min, max),
            < 6 => WholeUnits(random, min, max, TimeSpan.TicksPerDay),
            < 9 => Date(random, min, max) is { } date ? date.Ticks + (random.Below(4) == 0 ? TimeSpan.TicksPerDay - 1 : 0) : null,
            9 => WellKnownMoments[random.Below(WellKnownMoments.Length)],
            < 12 => WholeUnits(random, min, max, Units[random.Below(Units.Length)]),
            _ => null,
        };
    }

    /// <summary>A limit, noon, or a time without smaller units.</summary>
    internal static long? TimeOfDay(IRandom random, long min, long max)
    {
        return random.Below(16) switch
        {
            < 4 => Limit(random, min, max),
            4 => TimeSpan.TicksPerDay / 2,
            < 9 => WholeUnits(random, min, max, Units[1 + random.Below(Units.Length - 1)]),
            _ => null,
        };
    }

    /// <summary>A limit, the start or end of a month or year, or a leap day.</summary>
    internal static long? Day(IRandom random, long min, long max)
    {
        return random.Below(16) switch
        {
            < 3 => Limit(random, min, max),
            < 8 => Date(random, min, max)?.Ticks,
            8 => WellKnownMoments[random.Below(WellKnownMoments.Length)],
            _ => null,
        };
    }

    /// <summary>Zero, a limit, one unit of time, or a whole number of units.</summary>
    internal static long? Duration(IRandom random, long min, long max)
    {
        return random.Below(16) switch
        {
            < 2 => 0,
            < 4 => Limit(random, min, max),
            < 6 => Units[random.Below(Units.Length)] * Sign(random),
            6 => Sign(random),
            < 9 => WholeUnits(random, min, max, Units[random.Below(Units.Length)]),
            9 => (long)EdgeCases.SmallNumber(random, TimeSpan.TicksPerDay) * Sign(random),
            _ => null,
        };
    }

    private static int Sign(IRandom random)
    {
        return random.Below(2) == 0 ? 1 : -1;
    }

    private static long Limit(IRandom random, long min, long max)
    {
        return random.Below(4) switch
        {
            0 => min,
            1 => max,
            2 => min == max ? min : min + 1,
            _ => min == max ? max : max - 1,
        };
    }

    private static long WholeUnits(IRandom random, long min, long max, long unit)
    {
        var ticks = Between(random, min, max);
        return ticks - (ticks % unit);
    }

    private static DateTime? Date(IRandom random, long min, long max)
    {
        DateTime date = new(Between(random, min, max));
        switch (random.Below(5))
        {
            case 0:
                return new(date.Year, 1, 1);
            case 1:
                return new(date.Year, 12, 31);
            case 2:
                return new(date.Year, date.Month, 1);
            case 3:
                return new(date.Year, date.Month, DateTime.DaysInMonth(date.Year, date.Month));
            default:
                var leapYear = date.Year - (date.Year % 4);
                return leapYear > 0 && DateTime.IsLeapYear(leapYear) ? new(leapYear, 2, 29) : null;
        }
    }

    private static long Between(IRandom random, long min, long max)
    {
        return unchecked(min + (long)PrngAdapter.NextUInt64(random, (ulong)(max - min)));
    }
}