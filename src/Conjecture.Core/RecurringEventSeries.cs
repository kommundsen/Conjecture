// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

namespace Conjecture;

/// <summary>Events that repeat, within a window of time. Made by <see cref="Strategy.RecurringEvents"/>.</summary>
public sealed record RecurringEventSeries
{
    // Only Conjecture makes one, so that it can get more properties later, and the occurrences always fit the window.
    internal RecurringEventSeries(
        DateTimeOffset windowStart,
        DateTimeOffset windowEnd,
        IReadOnlyList<DateTimeOffset> occurrences,
        TimeZoneInfo zone,
        Func<DateTimeOffset, DateTimeOffset?> nextOccurrence)
    {
        WindowStart = windowStart;
        WindowEnd = windowEnd;
        Occurrences = occurrences;
        Zone = zone;
        NextOccurrence = nextOccurrence;
    }

    /// <summary>The inclusive start of the window.</summary>
    public DateTimeOffset WindowStart { get; internal init; }

    /// <summary>The inclusive end of the window.</summary>
    public DateTimeOffset WindowEnd { get; internal init; }

    /// <summary>All occurrences that fall within the window.</summary>
    public IReadOnlyList<DateTimeOffset> Occurrences { get; internal init; }

    /// <summary>The time zone of the events.</summary>
    public TimeZoneInfo Zone { get; }

    /// <summary>Gives the first occurrence after a moment, or <see langword="null"/> when there are no more.</summary>
    public Func<DateTimeOffset, DateTimeOffset?> NextOccurrence { get; }
}
