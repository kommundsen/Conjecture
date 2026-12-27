// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Globalization;

using Conjecture.Internal;

namespace Conjecture;

// Time zones, clocks, recurring events and cultures.
public static partial class Strategy
{
    /// <summary>
    /// Returns a strategy that picks a time zone, shrinking toward UTC. The zones are the same on every machine,
    /// so a seed gives the same zone everywhere. They include zones with unusual offsets.
    /// </summary>
    /// <param name="onlyDst">When <see langword="true"/>, only zones with daylight saving time.</param>
    public static Strategy<TimeZoneInfo> TimeZones(bool onlyDst = false)
    {
        return ElementOf(onlyDst ? TimeZoneData.DstZones : TimeZoneData.Zones);
    }

    /// <summary>Returns a strategy that picks an IANA time zone ID, such as <c>Europe/Paris</c>, from the zones in <see cref="TimeZones"/>.</summary>
    /// <param name="onlyDst">When <see langword="true"/>, only zones with daylight saving time.</param>
    public static Strategy<string> IanaTimeZoneIds(bool onlyDst = false)
    {
        return ElementOf(onlyDst ? TimeZoneData.DstIanaIds : TimeZoneData.IanaIds);
    }

    /// <summary>Returns a strategy that picks a Windows time zone ID, such as <c>Romance Standard Time</c>.</summary>
    public static Strategy<string> WindowsTimeZoneIds()
    {
        return ElementOf(TimeZoneData.WindowsIds);
    }

    /// <summary>Returns a strategy that creates a clock with a start between 2000 and 2050.</summary>
    /// <param name="create">Creates the clock from its start, such as <c>start => new FakeTimeProvider(start)</c>.</param>
    public static Strategy<TClock> Clocks<TClock>(Func<DateTimeOffset, TClock> create)
    {
        ArgumentNullException.ThrowIfNull(create);

        return ClockStarts().Select(create);
    }

    /// <summary>
    /// Returns a strategy that creates <paramref name="count"/> clocks that disagree about the time,
    /// by at most <paramref name="maxSkew"/>.
    /// </summary>
    /// <param name="count">Number of clocks. Must be at least 2.</param>
    /// <param name="maxSkew">Largest difference between two clocks. Must not be negative.</param>
    /// <param name="create">Creates a clock from its start, such as <c>start => new FakeTimeProvider(start)</c>.</param>
    public static Strategy<TClock[]> SkewedClocks<TClock>(int count, TimeSpan maxSkew, Func<DateTimeOffset, TClock> create)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(count, 2);
        ArgumentOutOfRangeException.ThrowIfLessThan(maxSkew, TimeSpan.Zero);
        ArgumentNullException.ThrowIfNull(create);

        var skews = Integers<long>(0, maxSkew.Ticks);

        return Compose(ctx =>
        {
            var start = ctx.Generate(ClockStarts());
            var clocks = new TClock[count];
            for (var i = 0; i < count; i++)
            {
                clocks[i] = create(start.AddTicks(ctx.Generate(skews)));
            }
            return clocks;
        });
    }

    /// <summary>
    /// Returns a strategy that creates a clock together with <paramref name="advanceCount"/> steps to move it by.
    /// The clock isn't moved yet.
    /// </summary>
    /// <param name="advanceCount">Number of steps. Must be at least 1.</param>
    /// <param name="maxJump">Largest size of a step. Must not be negative.</param>
    /// <param name="create">Creates the clock from its start, such as <c>start => new FakeTimeProvider(start)</c>.</param>
    /// <param name="allowBackward">
    /// When <see langword="true"/>, steps can be negative. <c>FakeTimeProvider.Advance</c> rejects those,
    /// so use <c>clock.AdjustTime(clock.GetUtcNow() + step)</c>.
    /// </param>
    public static Strategy<(TClock Clock, IReadOnlyList<TimeSpan> Advances)> ClocksWithAdvances<TClock>(
        int advanceCount, TimeSpan maxJump, Func<DateTimeOffset, TClock> create, bool allowBackward = false)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(advanceCount, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(maxJump, TimeSpan.Zero);
        ArgumentNullException.ThrowIfNull(create);

        var jumps = Integers<long>(allowBackward ? -maxJump.Ticks : 0L, maxJump.Ticks);

        return Compose<(TClock Clock, IReadOnlyList<TimeSpan> Advances)>(ctx =>
        {
            var clock = create(ctx.Generate(ClockStarts()));
            var advances = new TimeSpan[advanceCount];
            for (var i = 0; i < advanceCount; i++)
            {
                advances[i] = TimeSpan.FromTicks(ctx.Generate(jumps));
            }
            return (clock, advances);
        });
    }

    /// <summary>
    /// Returns a strategy that generates a <see cref="RecurringEventSeries"/> by walking
    /// <paramref name="nextOccurrence"/> from a random window start until <paramref name="window"/> elapses.
    /// </summary>
    public static Strategy<RecurringEventSeries> RecurringEvents(
        Func<DateTimeOffset, DateTimeOffset?> nextOccurrence,
        TimeZoneInfo zone,
        TimeSpan window)
    {
        ArgumentNullException.ThrowIfNull(nextOccurrence);
        ArgumentNullException.ThrowIfNull(zone);
        ArgumentOutOfRangeException.ThrowIfLessThan(window, TimeSpan.Zero);

        return Compose<RecurringEventSeries>(ctx =>
        {
            var windowStart = ctx.Generate(ClockStarts());
            var windowEnd = windowStart + window;
            List<DateTimeOffset> occurrences = [];
            var current = nextOccurrence(windowStart);
            var steps = 0;
            while (current is not null && current.Value <= windowEnd)
            {
                if (++steps > 10_000)
                {
                    throw new InvalidOperationException(
                        "nextOccurrence did not advance past the window after 10 000 steps. " +
                        "Ensure the delegate always returns a value strictly after its input.");
                }

                if (current.Value >= windowStart)
                {
                    occurrences.Add(current.Value);
                }

                current = nextOccurrence(current.Value);
            }
            return new RecurringEventSeries(windowStart, windowEnd, occurrences.AsReadOnly(), zone, nextOccurrence);
        });
    }

    /// <summary>Returns a strategy that generates <see cref="CultureInfo"/> values whose default calendar is exactly <typeparamref name="TCalendar"/>.</summary>
    public static Strategy<CultureInfo> CulturesByCalendar<TCalendar>() where TCalendar : Calendar
    {
        var cultures = CultureData.ByCalendar(typeof(TCalendar));

        return cultures.Length == 0
            ? throw new InvalidOperationException(
                $"No specific cultures found whose default calendar is {typeof(TCalendar).Name}.")
            : ElementOf(cultures);
    }

    /// <summary>Returns a strategy that generates <see cref="CultureInfo"/> values whose default calendar is not <see cref="GregorianCalendar"/>.</summary>
    public static Strategy<CultureInfo> CulturesNonGregorian()
    {
        return CultureData.NonGregorian.Length == 0
            ? throw new InvalidOperationException("No specific cultures found whose default calendar is non-Gregorian.")
            : ElementOf(CultureData.NonGregorian);
    }

    private static Strategy<DateTimeOffset> ClockStarts()
    {
        return DateTimeOffsets(
            new DateTimeOffset(2000, 1, 1, 0, 0, 0, TimeSpan.Zero),
            new DateTimeOffset(2050, 1, 1, 0, 0, 0, TimeSpan.Zero));
    }
}
