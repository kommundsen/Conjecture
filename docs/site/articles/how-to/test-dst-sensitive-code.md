# How to test DST-sensitive code

DST transitions cause production incidents in recurring jobs (a 2:00 AM task that fires twice in autumn or not at all in spring), time-window queries, and any code that converts between UTC and local time.
Conjecture's time strategies let you reproduce these conditions deterministically.

## Generate DST-heavy time zones

`Strategy.TimeZone(preferDst: true)` biases zone sampling toward zones with active DST rules:

```csharp
using Conjecture;

[PropertyTest]
public bool DailyJob_FiresExactlyOnce(int x)
{
    TimeZoneInfo zone = Strategy.TimeZone(preferDst: true).Sample();
    DateTimeOffset trigger = Strategy.DateTimeOffsets().NearDstTransition(zone).Sample();

    DailyJob job = new(zone);
    int fires = job.CountFirings(trigger, trigger.AddDays(1));
    return fires == 1;
}
```

## Target DST transition windows

`.NearDstTransition(zone?)` constrains values to within ±1 hour of a real DST transition in `zone` — the window where ambiguous and invalid local times occur:

```csharp
[PropertyTest]
public bool LocalTimeConversion_Roundtrips(int x)
{
    TimeZoneInfo zone = Strategy.TimeZone(preferDst: true).Sample();
    DateTimeOffset utc = Strategy.DateTimeOffsets().NearDstTransition(zone).Sample();

    DateTimeOffset local = TimeZoneInfo.ConvertTime(utc, zone);
    DateTimeOffset backToUtc = TimeZoneInfo.ConvertTimeToUtc(local.DateTime, zone);
    return backToUtc == utc;
}
```

If `zone` is `null`, each value uses a random zone with daylight saving time. The transitions are between 2020 and 2030, so a seed gives the same values every year.

## Use IANA zone IDs for cross-platform tests

`Strategy.IanaTimeZoneIds()` picks from about 20 zones that exist on Windows, Linux and macOS, so a seed gives the same zone everywhere:

```csharp
[PropertyTest]
public bool ZoneConversion_WorksAcrossPlatforms(int x)
{
    string ianaId = Strategy.IanaTimeZoneIds().Sample();
    TimeZoneInfo zone = TimeZoneInfo.FindSystemTimeZoneById(ianaId);
    return zone is not null;
}
```

For Windows timezone IDs, use `Strategy.WindowsTimeZoneIds()`. For DST-heavy IDs specifically, pass `preferDst: true`:

```csharp
string dstIanaId = Strategy.IanaTimeZoneIds(preferDst: true).Sample();
```

> [!NOTE]
> To try every zone on the machine, use `Strategy.SampledFrom(TimeZoneInfo.GetSystemTimeZones())`. The list differs between operating systems, so a seed can give another zone elsewhere.

## See also

- [Reference: Time strategies](../reference/time-strategies.md) — full API details
- [How to test recurring event schedules across DST](test-recurring-events-across-dst.md)
- [Explanation: Why time bugs are disproportionately dangerous](../explanation/time-bugs.md)
