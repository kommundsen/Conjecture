// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using Conjecture.Internal;

namespace Conjecture;

/// <summary>Extension methods on <see cref="Strategy{T}"/> for <see cref="TimeOnly"/> test value generation.</summary>
public static class TimeOnlyExtensions
{
    private const long Reach = 30 * TimeSpan.TicksPerSecond;

    private static readonly NearStrategies<TimeOnly> Near = new(
        static time => time.Ticks, static ticks => new(ticks), TimeOnly.MinValue, TimeOnly.MaxValue);

    extension(Strategy<TimeOnly> source)
    {
        /// <summary>Moves the times to within 30 seconds of midnight, at the start or the end of the day. They stay within the limits.</summary>
        /// <exception cref="ArgumentException">Thrown when the limits have no such time.</exception>
        public Strategy<TimeOnly> NearMidnight()
        {
            return Near.Create(source, "midnight", static (from, to) => Moments.Within([0, TimeSpan.TicksPerDay], from, to), Reach);
        }

        /// <summary>Moves the times to within 30 seconds of noon. They stay within the limits.</summary>
        /// <exception cref="ArgumentException">Thrown when the limits have no such time.</exception>
        public Strategy<TimeOnly> NearNoon()
        {
            return Near.Create(source, "noon", static (from, to) => Moments.Within([TimeSpan.TicksPerDay / 2], from, to), Reach);
        }

        /// <summary>Moves the times to the last 30 seconds of the day. They stay within the limits.</summary>
        /// <exception cref="ArgumentException">Thrown when the limits have no such time.</exception>
        public Strategy<TimeOnly> NearEndOfDay()
        {
            return Near.Create(source, "the end of the day", static (from, to) => Moments.Within([TimeSpan.TicksPerDay], from, to), Reach);
        }
    }
}
