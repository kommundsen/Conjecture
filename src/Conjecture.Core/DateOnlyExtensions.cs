// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using Conjecture.Internal;

namespace Conjecture;

/// <summary>Extension methods on <see cref="Strategy{T}"/> for <see cref="DateOnly"/> test value generation.</summary>
public static class DateOnlyExtensions
{
    private static readonly NearStrategies<DateOnly> Near = new(
        static date => date.DayNumber, static day => DateOnly.FromDayNumber((int)day), DateOnly.MinValue, DateOnly.MaxValue);

    extension(Strategy<DateOnly> source)
    {
        /// <summary>Moves the dates to the first or last day of a month. They stay within the limits. Without limits, they are from 2000 to 2099.</summary>
        /// <exception cref="ArgumentException">Thrown when no month starts or ends within the limits.</exception>
        public Strategy<DateOnly> NearMonthBoundary()
        {
            return Near.Create(
                source, "the start or end of a month", Moments.MonthBoundaries, reach: 0, (new(2000, 1, 1), new(2099, 12, 31)));
        }

        /// <summary>
        /// Moves the dates to 28 or 29 February or 1 March of a leap year. They stay within the limits. Without limits, they are from 1970 to 2400.
        /// </summary>
        /// <exception cref="ArgumentException">Thrown when the limits have no such day.</exception>
        public Strategy<DateOnly> NearLeapDay()
        {
            return Near.Create(source, "29 February", Moments.LeapDays, reach: 1, (new(1970, 1, 1), new(2400, 12, 31)));
        }
    }
}
