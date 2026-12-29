# Time strategies reference

Strategies for time zones, clocks, recurring events and values near time boundaries. They are in `Conjecture.Core`.

## Time zones

### `Strategy.TimeZones(bool onlyDst = false)`

```csharp
Strategy<TimeZoneInfo> Strategy.TimeZones(bool onlyDst = false)
```

Picks from about 20 zones that exist on Windows, Linux and macOS, so a seed gives the same zone everywhere. They include zones with unusual offsets. With `onlyDst: true`, picks only zones with daylight saving time. Shrinks toward UTC. A `TimeZoneInfo` test parameter uses this strategy.

To try every zone on the machine, use `Strategy.ElementOf(TimeZoneInfo.GetSystemTimeZones())`.

### `Strategy.IanaTimeZoneIds(bool onlyDst = false)`

```csharp
Strategy<string> Strategy.IanaTimeZoneIds(bool onlyDst = false)
```

Picks the IANA ID of one of the same zones, such as `Europe/Paris`.

### `Strategy.WindowsTimeZoneIds()`

```csharp
Strategy<string> Strategy.WindowsTimeZoneIds()
```

Picks the Windows ID of one of the same zones, such as `Romance Standard Time`. For code that stores or reads Windows IDs.

## Clocks

These work with any clock type. `create` makes a clock from its start, which is between 2000 and 2050. With `FakeTimeProvider` from the package `Microsoft.Extensions.TimeProvider.Testing`, pass `start => new FakeTimeProvider(start)`.

### `Strategy.Clocks(create)`

```csharp
Strategy<TClock> Strategy.Clocks<TClock>(Func<DateTimeOffset, TClock> create)
```

Creates one clock.

### `Strategy.SkewedClocks(count, maxSkew, create)`

```csharp
Strategy<TClock[]> Strategy.SkewedClocks<TClock>(
    int count, TimeSpan maxSkew, Func<DateTimeOffset, TClock> create)
```

Creates `count` clocks that disagree by at most `maxSkew`. `count` must be at least 2. For tests of distributed systems, where each machine has its own clock.

### `Strategy.ClocksWithAdvances(advanceCount, maxJump, create, allowBackward)`

```csharp
Strategy<(TClock Clock, IReadOnlyList<TimeSpan> Advances)> Strategy.ClocksWithAdvances<TClock>(
    int advanceCount, TimeSpan maxJump, Func<DateTimeOffset, TClock> create, bool allowBackward = false)
```

Creates a clock and `advanceCount` steps to move it by, each at most `maxJump`. The clock isn't moved yet:

```csharp
public class TokenServiceTests
{
    private static Strategy<(FakeTimeProvider Clock, IReadOnlyList<TimeSpan> Advances)> JumpingClocks()
    {
        return Strategy.ClocksWithAdvances(
            advanceCount: 5, maxJump: TimeSpan.FromMinutes(10), start => new FakeTimeProvider(start));
    }

    [PropertyTest]
    public void Token_StaysValidWhenTheClockJumps(
        [FromMethod(nameof(JumpingClocks))] (FakeTimeProvider Clock, IReadOnlyList<TimeSpan> Advances) example)
    {
        TokenService service = new(example.Clock);

        foreach (var advance in example.Advances)
        {
            example.Clock.Advance(advance);
            service.RefreshIfNeeded();

            Assert.True(service.Token.IsValid);
        }
    }
}
```

With `allowBackward: true`, steps can be negative. `FakeTimeProvider.Advance` rejects those, so use `clock.AdjustTime(clock.GetUtcNow() + advance)`.

## Recurring events

### `Strategy.RecurringEvents(...)`

```csharp
Strategy<RecurringEventSeries> Strategy.RecurringEvents(
    Func<DateTimeOffset, DateTimeOffset?> nextOccurrence,
    TimeZoneInfo zone,
    TimeSpan window)
```

Picks a random start and calls `nextOccurrence` again and again until `window` is over. `nextOccurrence` must return a later time than it gets, or `null` when there are no more events. More than 10,000 events in one window, or a time that never moves on, give an `InvalidOperationException`.

### `RecurringEventSeries` record

| Property | Description |
|---|---|
| `DateTimeOffset WindowStart` | Start of the window |
| `DateTimeOffset WindowEnd` | End of the window |
| `IReadOnlyList<DateTimeOffset> Occurrences` | The events in the window, in order |
| `TimeZoneInfo Zone` | The time zone |
| `Func<DateTimeOffset, DateTimeOffset?> NextOccurrence` | The function you gave |

### `.NearDstTransition()` on `Strategy<RecurringEventSeries>`

```csharp
Strategy<RecurringEventSeries> NearDstTransition()
```

Moves the window so that the clocks change during it, in the time zone of the series. If they never change there, the series stays as it is.

## DateTimeOffset extension methods

Use them after `Strategy.DateTimeOffsets()`. The limits of the strategy hold, so `Strategy.DateTimeOffsets(min, max).NearMidnight()` stays between `min` and `max`. If no such moment is close to the limits, the method throws an `ArgumentException`.

| Method | Description |
|---|---|
| `.NearMidnight()` | ±30 min of midnight UTC |
| `.NearLeapDay()` | ±1 day of Feb 29 in a leap year |
| `.NearEpoch()` | ±1 hour of 1970-01-01, the lowest and highest value, or 2038-01-19 |
| `.NearDstTransition(TimeZoneInfo? zone)` | ±1 hour of a change to or from daylight saving time |
| `.WithPrecision(TimeSpan precision)` | Rounded down to `precision` |
| `.WithStrippedOffset()` | With a copy that lost its offset |

### `.NearDstTransition(TimeZoneInfo? zone = null)`

```csharp
Strategy<DateTimeOffset> NearDstTransition(TimeZoneInfo? zone = null)
```

Values within 1 hour of a change to or from daylight saving time in `zone`. The changes are between 2020 and 2030, so a seed gives the same values every year. If the strategy has limits outside those years, the changes within its limits are used. Without a zone, each value uses one from `Strategy.TimeZones(onlyDst: true)`. If `zone` never changes its time, the values stay as they are.

### `.WithPrecision(TimeSpan precision)`

```csharp
Strategy<DateTimeOffset> WithPrecision(TimeSpan precision)
```

Rounds each value down to `precision`, as many databases do. `precision` must be above zero.

### `.WithStrippedOffset()`

```csharp
Strategy<(DateTimeOffset Original, DateTimeOffset Stripped)> WithStrippedOffset()
```

Gives each value together with the same clock time at offset zero, as you get from a database that drops the offset.

## DateOnly extension methods

Use them after `Strategy.DateOnlys()`. The limits of the strategy hold, and the method throws an `ArgumentException` if no such date is within them.

### `.NearMonthBoundary()`

```csharp
Strategy<DateOnly> NearMonthBoundary()
```

The first or last day of a random month. Without limits, the years are 2000–2099.

### `.NearLeapDay()`

```csharp
Strategy<DateOnly> NearLeapDay()
```

Dates within 1 day of February 29 in a leap year. Without limits, the years are 1970–2400.

## TimeOnly extension methods

Use them after `Strategy.TimeOnlys()`. The limits of the strategy hold, and the method throws an `ArgumentException` if no such time is within them.

### `.NearMidnight()`

```csharp
Strategy<TimeOnly> NearMidnight()
```

Times within 30 seconds of midnight, before and after it.

### `.NearNoon()`

```csharp
Strategy<TimeOnly> NearNoon()
```

Times within 30 seconds of 12:00, before and after it.

### `.NearEndOfDay()`

```csharp
Strategy<TimeOnly> NearEndOfDay()
```

Times in the last 30 seconds of the day.

## DateTime extension methods

Use them after `Strategy.DateTimes()`.

### `.WithKinds()`

```csharp
Strategy<(DateTime Value, DateTimeKind Kind)> WithKinds()
```

Gives each `DateTime` with a `DateTimeKind`: `Utc`, `Local` or `Unspecified`, equally often. Shrinks toward `Utc`.

## Culture and calendar strategies

They pick cultures of a country, such as `th-TH`, by the calendar they use. For any culture, use [`Strategy.Cultures()`](strategies.md#strategycultures).

### `Strategy.CulturesByCalendar<TCalendar>()`

```csharp
Strategy<CultureInfo> Strategy.CulturesByCalendar<TCalendar>() where TCalendar : Calendar
```

Picks a culture whose default calendar is `TCalendar`. A calendar that inherits from `TCalendar` doesn't count. For several calendars, combine them with `Strategy.OneOf(...)`.

> [!NOTE]
> The cultures depend on the operating system. If none uses `TCalendar`, you get an `InvalidOperationException`. On Windows, that happens for `HijriCalendar` and `JapaneseCalendar`. For tests that run everywhere, use `Strategy.CulturesNonGregorian()`.

### `Strategy.CulturesNonGregorian()`

```csharp
Strategy<CultureInfo> Strategy.CulturesNonGregorian()
```

Picks a culture whose default calendar isn't the Gregorian one, such as the Persian or Thai Buddhist calendar. If the operating system has none, you get an `InvalidOperationException`.
