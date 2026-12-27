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

    // Shorter than any daylight saving period.
    private static readonly TimeSpan Step = TimeSpan.FromDays(7);

    private static readonly ConcurrentDictionary<TimeZoneInfo, DateTimeOffset[]> Cache = new();

    internal static DateTimeOffset[] Of(TimeZoneInfo zone)
    {
        return Cache.GetOrAdd(zone, static zone => [.. Find(zone, First, Last)]);
    }

    /// <summary>The transitions of the usual years between two moments. If there are none, those of other years.</summary>
    internal static IEnumerable<DateTimeOffset> Within(TimeZoneInfo zone, long from, long to)
    {
        DateTimeOffset[] usual = [.. Of(zone).Where(change => change.UtcTicks >= from && change.UtcTicks <= to)];
        if (usual.Length > 0 || (from <= First.UtcTicks && to >= Last.UtcTicks))
        {
            return usual;
        }

        // Finding one looks up to a week further.
        var min = DateTimeOffset.MinValue.UtcTicks + (2 * Step.Ticks);
        var max = DateTimeOffset.MaxValue.UtcTicks - (2 * Step.Ticks);
        return Find(zone, new(Math.Clamp(from, min, max), TimeSpan.Zero), new(Math.Clamp(to, min, max), TimeSpan.Zero))
            .Where(change => change.UtcTicks >= from && change.UtcTicks <= to);
    }

    private static IEnumerable<DateTimeOffset> Find(TimeZoneInfo zone, DateTimeOffset first, DateTimeOffset last)
    {
        for (var start = first; start < last; start += Step)
        {
            var end = start + Step;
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
