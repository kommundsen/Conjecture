# How to test recurring event schedules across DST

A job at 02:30 local time has a problem twice a year: in spring that time doesn't exist, and in autumn it happens twice. `Strategy.RecurringEvents` runs your schedule over a random period, and `.NearDstTransition()` moves the period to a change of the clock.

## Describe the schedule

Write a function that returns the next time after a given moment, or `null` when there is none. This one runs every day at 02:30 local time, and moves a time that doesn't exist one hour ahead:

```csharp
public static class DailyReport
{
    public static DateTimeOffset? Next(DateTimeOffset after, TimeZoneInfo zone)
    {
        var day = TimeZoneInfo.ConvertTime(after, zone).Date;
        while (true)
        {
            var local = day.AddHours(2.5);
            local = zone.IsInvalidTime(local) ? local.AddHours(1) : local;
            DateTimeOffset next = new(local, zone.GetUtcOffset(local));
            if (next > after)
            {
                return next;
            }

            day = day.AddDays(1);
        }
    }
}
```

> [!WARNING]
> The function must return a time after its input. `Strategy.RecurringEvents` throws an `InvalidOperationException` after 10,000 steps.

## Test it around the changes

```csharp
using Conjecture;

public class DailyReportTests
{
    private static readonly TimeZoneInfo Oslo = TimeZoneInfo.FindSystemTimeZoneById("Europe/Oslo");

    private static Strategy<RecurringEventSeries> Weeks()
    {
        return Strategy.RecurringEvents(after => DailyReport.Next(after, Oslo), Oslo, TimeSpan.FromDays(7))
            .NearDstTransition();
    }

    [PropertyTest]
    public void Report_RunsOncePerDay([FromMethod(nameof(Weeks))] RecurringEventSeries week)
    {
        var days = week.Occurrences
            .Select(time => TimeZoneInfo.ConvertTime(time, week.Zone).Date)
            .ToList();

        Assert.InRange(days.Count, 6, 8);
        Assert.Equal(days.Distinct(), days);
    }
}
```

A `RecurringEventSeries` has the period (`WindowStart` and `WindowEnd`), the `Occurrences` in it, the `Zone` and the function.

A schedule that adds 24 hours to the last run passes most tests of this kind, but drifts to 01:30 or 03:30 after a change. To find that, also check the local time of each occurrence.

## Use a scheduling library

The function can call any library. With NCrontab, for example, pass it the local time and convert the result back:

```csharp
using NCrontab;

public static class CronReport
{
    private static readonly CrontabSchedule Schedule = CrontabSchedule.Parse("30 2 * * *");

    public static DateTimeOffset? Next(DateTimeOffset after, TimeZoneInfo zone)
    {
        var next = Schedule.GetNextOccurrence(TimeZoneInfo.ConvertTime(after, zone).DateTime);
        return new DateTimeOffset(next, zone.GetUtcOffset(next));
    }
}
```

## See also

- [Reference: Time strategies](../reference/time-strategies.md)
- [How to test DST-sensitive code](test-dst-sensitive-code.md)
- [Explanation: Why time bugs are disproportionately dangerous](../explanation/time-bugs.md)
