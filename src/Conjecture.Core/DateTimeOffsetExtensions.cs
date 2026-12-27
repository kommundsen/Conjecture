// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using Conjecture.Internal;

namespace Conjecture;

/// <summary>Extension methods on <see cref="Strategy{T}"/> for <see cref="DateTimeOffset"/> edge-case generation.</summary>
public static class DateTimeOffsetExtensions
{
    private static readonly NearStrategies<DateTimeOffset> Near = new(
        static value => value.UtcTicks, static ticks => new(ticks, TimeSpan.Zero), DateTimeOffset.MinValue, DateTimeOffset.MaxValue);

    private static readonly DateTimeOffset[] Epochs =
    [
        new(1, 1, 2, 0, 0, 0, TimeSpan.Zero),
        new(1970, 1, 1, 0, 0, 0, TimeSpan.Zero),
        new(2038, 1, 19, 0, 0, 0, TimeSpan.Zero),
        new(9999, 12, 30, 0, 0, 0, TimeSpan.Zero),
    ];

    extension(Strategy<DateTimeOffset> source)
    {
        /// <summary>Moves the values to within 30 minutes of midnight UTC. They stay within the limits.</summary>
        /// <exception cref="ArgumentException">Thrown when the limits have no such moment.</exception>
        public Strategy<DateTimeOffset> NearMidnight()
        {
            return Near.Create(source, "midnight UTC", Moments.Midnights, 30 * TimeSpan.TicksPerMinute);
        }

        /// <summary>
        /// Moves the values to within a day of the start of 29 February, UTC. They stay within the limits. Without limits, they are from 1970 to 2400.
        /// </summary>
        /// <exception cref="ArgumentException">Thrown when the limits have no such moment.</exception>
        public Strategy<DateTimeOffset> NearLeapDay()
        {
            return Near.Create(
                source,
                "29 February",
                static (from, to) => Moments.Within(
                    Moments.LeapDays(from / TimeSpan.TicksPerDay, to / TimeSpan.TicksPerDay).Select(static day => day * TimeSpan.TicksPerDay), from, to),
                TimeSpan.TicksPerDay,
                (new(1970, 1, 1, 0, 0, 0, TimeSpan.Zero), new(2400, 12, 31, 0, 0, 0, TimeSpan.Zero)));
        }

        /// <summary>
        /// Moves the values to within an hour of 1 January 1970, 19 January 2038, or the day after the first or before the last date there is.
        /// They stay within the limits.
        /// </summary>
        /// <exception cref="ArgumentException">Thrown when the limits have no such moment.</exception>
        public Strategy<DateTimeOffset> NearEpoch()
        {
            return Near.Create(
                source,
                "1 January 1970, 19 January 2038, or the first or last date",
                static (from, to) => Moments.Within(Epochs.Select(static epoch => epoch.UtcTicks), from, to),
                TimeSpan.TicksPerHour);
        }

        /// <summary>
        /// Moves the values to within an hour of a change to or from daylight saving time in <paramref name="zone"/>. They stay within the
        /// limits, and are between 2020 and 2030 if the limits allow it. If the zone has no change there, the values stay as they are.
        /// </summary>
        /// <param name="zone">The time zone. Without one, each value uses one from <c>Strategy.TimeZones(onlyDst: true)</c>.</param>
        /// <exception cref="ArgumentException">Thrown without a zone, when no zone has a change within the limits.</exception>
        public Strategy<DateTimeOffset> NearDstTransition(TimeZoneInfo? zone = null)
        {
            if (zone is not null)
            {
                return NearChange(source, zone) ?? source;
            }

            Strategy<DateTimeOffset>[] zones = [.. TimeZoneData.DstZones.Select(dstZone => NearChange(source, dstZone)).OfType<Strategy<DateTimeOffset>>()];
            return zones.Length == 0
                ? throw NearStrategies<DateTimeOffset>.NothingNear(source, "a change to or from daylight saving time")
                : Strategy.OneOf(zones);
        }

        /// <summary>
        /// Returns a strategy that truncates each generated value to <paramref name="precision"/>,
        /// simulating provider-imposed precision stripping (e.g. SQL Server datetime2(3) rounds to milliseconds).
        /// </summary>
        public Strategy<DateTimeOffset> WithPrecision(TimeSpan precision)
        {
            return precision.Ticks <= 0
                ? throw new ArgumentOutOfRangeException(nameof(precision), precision, "precision must be positive.")
                : source.Select(dto => new DateTimeOffset(dto.Ticks - dto.Ticks % precision.Ticks, dto.Offset));
        }

        /// <summary>
        /// Returns a strategy that pairs each generated value with its offset-stripped counterpart (Offset → Zero),
        /// simulating providers that lose the UTC offset on roundtrip.
        /// </summary>
        public Strategy<(DateTimeOffset Original, DateTimeOffset Stripped)> WithStrippedOffset()
        {
            return Strategy.Compose<(DateTimeOffset Original, DateTimeOffset Stripped)>(ctx =>
            {
                var dto = ctx.Generate(source);

                // The UTC time has to be a valid date too, which limits the offsets near the first and last date.
                var earliest = Math.Max(-840, (dto.Ticks - DateTime.MaxValue.Ticks) / TimeSpan.TicksPerMinute);
                var latest = Math.Min(840, dto.Ticks / TimeSpan.TicksPerMinute);
                var offsetMinutes = ctx.Generate(Strategy.Integers((int)earliest, (int)latest));
                var offset = TimeSpan.FromMinutes(offsetMinutes);
                DateTimeOffset original = new(dto.Ticks, offset);
                DateTimeOffset stripped = new(dto.Ticks, TimeSpan.Zero);
                return (original, stripped);
            });
        }
    }

    private static Strategy<DateTimeOffset>? NearChange(Strategy<DateTimeOffset> source, TimeZoneInfo zone)
    {
        return Near.TryCreate(
            source, (from, to) => [.. ZoneTransitions.Within(zone, from, to).Select(static change => change.UtcTicks)], TimeSpan.TicksPerHour);
    }
}
