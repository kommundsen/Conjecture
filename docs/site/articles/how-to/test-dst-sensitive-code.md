# How to test DST-sensitive code

When a time zone changes to or from daylight saving time (DST), one hour doesn't exist, or happens twice. A job at 02:30 then runs twice or not at all, and a local time can mean two moments. Conjecture's time strategies make values close to these changes, so an ordinary property finds the bugs.

## Generate moments near a change

Pick a zone, then a moment within an hour of one of its changes:

```csharp
using Conjecture;

public class LocalTimeTests
{
    private static Strategy<(TimeZoneInfo Zone, DateTimeOffset Moment)> NearChanges()
    {
        return from zone in Strategy.TimeZones(onlyDst: true)
               from moment in Strategy.DateTimeOffsets().NearDstTransition(zone)
               select (zone, moment);
    }

    [PropertyTest]
    public void LocalTime_CanBeConvertedBack([FromMethod(nameof(NearChanges))] (TimeZoneInfo Zone, DateTimeOffset Moment) example)
    {
        var local = TimeZoneInfo.ConvertTime(example.Moment, example.Zone).DateTime;

        var back = TimeZoneInfo.ConvertTimeToUtc(local, example.Zone);

        Assert.Equal(example.Moment.UtcDateTime, back);
    }
}
```

This test fails, because `local` no longer says which of the two hours in autumn it was. Keep the `DateTimeOffset`, or the UTC time together with the zone.

`onlyDst: true` picks only zones that have daylight saving time. Without a zone, `NearDstTransition()` uses a random one of these for each value. The changes are between 2020 and 2030, so a seed gives the same values every year. For other years, give `Strategy.DateTimeOffsets(min, max)` limits.

## Generate zone IDs

Use IDs for code that stores or reads them. `Strategy.IanaTimeZoneIds()` picks from about 20 zones that exist on Windows, Linux and macOS, so a seed gives the same zone everywhere:

```csharp
private static Strategy<string> ZoneIds()
{
    return Strategy.IanaTimeZoneIds();
}

[PropertyTest]
public void ZoneId_GivesTheZone([FromMethod(nameof(ZoneIds))] string id)
{
    Assert.Equal(id, TimeZoneInfo.FindSystemTimeZoneById(id).Id);
}
```

`Strategy.IanaTimeZoneIds(onlyDst: true)` picks only zones with daylight saving time, and `Strategy.WindowsTimeZoneIds()` gives Windows IDs.

> [!NOTE]
> To try every zone on the machine, use `Strategy.ElementOf(TimeZoneInfo.GetSystemTimeZones())`. The list differs between operating systems, so a seed can give another zone elsewhere.

## See also

- [Reference: Time strategies](../reference/time-strategies.md)
- [How to test recurring event schedules across DST](test-recurring-events-across-dst.md)
- [Explanation: Why time bugs are disproportionately dangerous](../explanation/time-bugs.md)
