// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/


using System.Collections.Concurrent;

namespace Conjecture.Internal;

/// <summary>Finds the moments when a time zone changes its offset from UTC.</summary>
internal static class ZoneTransitions
{
    // Fixed years, and not the years around today, so that a seed gives the same values next year.
    private static readonly DateTimeOffset First = new(2020, 1, 1, 0, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Last = new(2030, 1, 1, 0, 0, 0, TimeSpan.Zero);

    private static readonly ConcurrentDictionary<TimeZoneInfo, DateTimeOffset[]> Cache = new();

    internal static DateTimeOffset[] Of(TimeZoneInfo zone)
    {
        return Cache.GetOrAdd(zone, static zone => [.. Find(zone)]);
    }

    private static IEnumerable<DateTimeOffset> Find(TimeZoneInfo zone)
    {
        var step = TimeSpan.FromDays(7); // shorter than any daylight saving period

        for (var start = First; start < Last; start += step)
        {
            var end = start + step;
            if (zone.GetUtcOffset(start) != zone.GetUtcOffset(end))
            {
                yield return FindChange(zone, start, end);
            }
        }
    }

    private static DateTimeOffset FindChange(TimeZoneInfo zone, DateTimeOffset before, DateTimeOffset after)
    {
        var oldOffset = zone.GetUtcOffset(before);

        while (after - before > TimeSpan.FromTicks(1))
        {
            var middle = before + ((after - before) / 2);
            if (zone.GetUtcOffset(middle) == oldOffset)
            {
                before = middle;
            }
            else
            {
                after = middle;
            }
        }

        return after;
    }
}
