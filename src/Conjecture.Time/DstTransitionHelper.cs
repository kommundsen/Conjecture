// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

namespace Conjecture.Time;

internal static class DstTransitionHelper
{
    internal static List<DateTimeOffset> GetTransitionsUtc(TimeZoneInfo zone, int yearMinus, int yearPlus)
    {
        List<DateTimeOffset> transitions = [];
        var currentYear = DateTimeOffset.UtcNow.Year;

        foreach (var rule in zone.GetAdjustmentRules())
        {
            for (var year = currentYear - yearMinus; year <= currentYear + yearPlus; year++)
            {
                if (rule.DateStart.Year > year || rule.DateEnd.Year < year)
                {
                    continue;
                }

                var standardOffset = zone.BaseUtcOffset;
                var dstOffset = zone.BaseUtcOffset + rule.DaylightDelta;

                var start = ToUtc(rule.DaylightTransitionStart, year, standardOffset);
                var end = ToUtc(rule.DaylightTransitionEnd, year, dstOffset);

                if (start is not null)
                {
                    transitions.Add(start.Value);
                }

                if (end is not null)
                {
                    transitions.Add(end.Value);
                }
            }
        }

        return transitions;
    }

    private static DateTimeOffset? ToUtc(TimeZoneInfo.TransitionTime transition, int year, TimeSpan localOffset)
    {
        try
        {
            var localDt = GetTransitionDate(transition, year);
            return new DateTimeOffset(localDt - localOffset, TimeSpan.Zero);
        }
        catch (ArgumentOutOfRangeException)
        {
            return null;
        }
    }

    internal static DateTime GetTransitionDate(TimeZoneInfo.TransitionTime transition, int year) =>
        transition.IsFixedDateRule
            ? new DateTime(year, transition.Month, transition.Day,
                transition.TimeOfDay.Hour, transition.TimeOfDay.Minute, transition.TimeOfDay.Second)
            : GetFloatingTransitionDate(year, transition);

    private static DateTime GetFloatingTransitionDate(int year, TimeZoneInfo.TransitionTime transition)
    {
        var firstDayOfMonth = (int)new DateTime(year, transition.Month, 1).DayOfWeek;
        var targetDay = (int)transition.DayOfWeek;
        var offset = (targetDay - firstDayOfMonth + 7) % 7;
        var day = 1 + offset + ((transition.Week - 1) * 7);

        var daysInMonth = DateTime.DaysInMonth(year, transition.Month);
        while (day > daysInMonth)
        {
            day -= 7;
        }

        return new DateTime(year, transition.Month, day,
            transition.TimeOfDay.Hour, transition.TimeOfDay.Minute, transition.TimeOfDay.Second);
    }
}