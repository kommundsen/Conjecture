// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using Conjecture.Internal;

namespace Conjecture;

/// <summary>Extension methods on <see cref="Strategy{T}"/> for <see cref="DateTimeOffset"/> edge-case generation.</summary>
public static class DateTimeOffsetExtensions
{
    private static readonly DateTimeOffset[] EpochAnchors =
    [
        new(1970, 1, 1, 0, 0, 0, TimeSpan.Zero),
        new(1, 1, 2, 0, 0, 0, TimeSpan.Zero),
        new(9999, 12, 30, 0, 0, 0, TimeSpan.Zero),
        new(2038, 1, 19, 0, 0, 0, TimeSpan.Zero),
    ];

    extension(Strategy<DateTimeOffset> s)
    {
        /// <summary>Returns a strategy that generates values within ±30 minutes of midnight UTC.</summary>
        public Strategy<DateTimeOffset> NearMidnight()
        {
            return Strategy.Compose<DateTimeOffset>(ctx =>
            {
                var base_ = ctx.Generate(s);
                DateTimeOffset utcDate = new(base_.UtcDateTime.Date, TimeSpan.Zero);
                var jitterTicks = ctx.Generate(Strategy.Integers<long>(
                    -TimeSpan.FromMinutes(30).Ticks,
                    TimeSpan.FromMinutes(30).Ticks));
                // The first midnight there is has nothing before it.
                return new DateTimeOffset(Math.Max(utcDate.Ticks + jitterTicks, 0), TimeSpan.Zero);
            });
        }

        /// <summary>Returns a strategy that generates values within ±1 day of Feb 29 in a leap year.</summary>
        public Strategy<DateTimeOffset> NearLeapDay()
        {
            return Strategy.Compose<DateTimeOffset>(ctx =>
            {
                var year = ctx.Generate(Strategy.Integers<int>(1970, 2400));
                ctx.Assume(DateTime.IsLeapYear(year));
                DateTimeOffset feb29 = new(year, 2, 29, 0, 0, 0, TimeSpan.Zero);
                var jitterTicks = ctx.Generate(Strategy.Integers<long>(
                    -TimeSpan.FromDays(1).Ticks,
                    TimeSpan.FromDays(1).Ticks));
                return feb29.AddTicks(jitterTicks);
            });
        }

        /// <summary>Returns a strategy that generates values near well-known epoch anchors.</summary>
        public Strategy<DateTimeOffset> NearEpoch()
        {
            var maxJitter = TimeSpan.FromHours(1).Ticks;

            return Strategy.Compose<DateTimeOffset>(ctx =>
            {
                var index = ctx.Generate(Strategy.Integers<int>(0, EpochAnchors.Length - 1));
                var anchor = EpochAnchors[index];
                var jitterTicks = ctx.Generate(Strategy.Integers<long>(-maxJitter, maxJitter));
                var clampedTicks = Math.Clamp(
                    anchor.Ticks + jitterTicks,
                    DateTimeOffset.MinValue.Ticks,
                    DateTimeOffset.MaxValue.Ticks);
                return new DateTimeOffset(clampedTicks, TimeSpan.Zero);
            });
        }

        /// <summary>
        /// Returns a strategy that generates values within ±1 hour of a DST transition in <paramref name="zone"/>,
        /// between 2020 and 2030. Without a zone, each value uses one from <c>Strategy.TimeZones(preferDst: true)</c>.
        /// </summary>
        public Strategy<DateTimeOffset> NearDstTransition(TimeZoneInfo? zone = null)
        {
            return Strategy.Compose<DateTimeOffset>(ctx =>
            {
                var resolvedZone = zone ?? ctx.Generate(Strategy.TimeZones(preferDst: true));
                var transitions = ZoneTransitions.Of(resolvedZone);

                if (transitions.Length == 0)
                {
                    return ctx.Generate(s.NearEpoch());
                }

                var index = ctx.Generate(Strategy.Integers<int>(0, transitions.Length - 1));
                var transition = transitions[index];
                var jitterTicks = ctx.Generate(Strategy.Integers<long>(
                    -TimeSpan.FromHours(1).Ticks,
                    TimeSpan.FromHours(1).Ticks));
                return transition.AddTicks(jitterTicks);
            });
        }

        /// <summary>
        /// Returns a strategy that truncates each generated value to <paramref name="precision"/>,
        /// simulating provider-imposed precision stripping (e.g. SQL Server datetime2(3) rounds to milliseconds).
        /// </summary>
        public Strategy<DateTimeOffset> WithPrecision(TimeSpan precision)
        {
            return precision.Ticks <= 0
                ? throw new ArgumentOutOfRangeException(nameof(precision), precision, "precision must be positive.")
                : s.Select(dto => new DateTimeOffset(dto.Ticks - dto.Ticks % precision.Ticks, dto.Offset));
        }

        /// <summary>
        /// Returns a strategy that pairs each generated value with its offset-stripped counterpart (Offset → Zero),
        /// simulating providers that lose the UTC offset on roundtrip.
        /// </summary>
        public Strategy<(DateTimeOffset Original, DateTimeOffset Stripped)> WithStrippedOffset()
        {
            return Strategy.Compose<(DateTimeOffset Original, DateTimeOffset Stripped)>(ctx =>
            {
                var dto = ctx.Generate(s);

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
}