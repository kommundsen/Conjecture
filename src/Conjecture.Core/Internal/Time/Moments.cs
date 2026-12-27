// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Collections;

namespace Conjecture.Internal;

/// <summary>Finds moments that often break code. A day is the number of days since the first date.</summary>
internal static class Moments
{
    private static readonly int LastDay = DateOnly.MaxValue.DayNumber;

    /// <summary>Those of <paramref name="moments"/> from <paramref name="from"/> to <paramref name="to"/>.</summary>
    internal static IReadOnlyList<long> Within(IEnumerable<long> moments, long from, long to)
    {
        return [.. moments.Where(moment => moment >= from && moment <= to)];
    }

    /// <summary>The start of each day, in ticks. Also the end of the last day.</summary>
    internal static IReadOnlyList<long> Midnights(long from, long to)
    {
        var first = Math.Max(0, (from + TimeSpan.TicksPerDay - 1) / TimeSpan.TicksPerDay);
        return new DayStarts((int)first, (int)Math.Max(0, (to / TimeSpan.TicksPerDay) - first + 1));
    }

    /// <summary>Each 29 February, in days.</summary>
    internal static IReadOnlyList<long> LeapDays(long from, long to)
    {
        return Within(
            Years(from, to).Where(DateTime.IsLeapYear).Select(static year => (long)new DateOnly(year, 2, 29).DayNumber), from, to);
    }

    /// <summary>The first and last day of each month, in days.</summary>
    internal static IReadOnlyList<long> MonthBoundaries(long from, long to)
    {
        return Within(
            from year in Years(@from, to)
            from month in Enumerable.Range(1, 12)
            from day in new[] { 1, DateTime.DaysInMonth(year, month) }
            select (long)new DateOnly(year, month, day).DayNumber,
            from,
            to);
    }

    private static IEnumerable<int> Years(long from, long to)
    {
        var first = YearOf(from);
        return Enumerable.Range(first, YearOf(to) - first + 1);
    }

    private static int YearOf(long day)
    {
        return DateOnly.FromDayNumber((int)Math.Clamp(day, 0, LastDay)).Year;
    }

    /// <summary>There are millions, so none is stored.</summary>
    private sealed class DayStarts(int first, int count) : IReadOnlyList<long>
    {
        public int Count => count;

        public long this[int index] => (first + index) * TimeSpan.TicksPerDay;

        public IEnumerator<long> GetEnumerator()
        {
            return Enumerable.Range(0, count).Select(index => this[index]).GetEnumerator();
        }

        IEnumerator IEnumerable.GetEnumerator()
        {
            return GetEnumerator();
        }
    }
}
