# Time strategies reference

Strategies for time zones, clocks, recurring events and values near time boundaries. They are in `Conjecture.Core`.

---

## TimeZoneInfo strategies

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

---

## Clock strategies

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

---

## Recurring event strategies

### `Strategy.RecurringEvents(...)`

```csharp
Strategy<RecurringEventSeries> Strategy.RecurringEvents(
    Func<DateTimeOffset, DateTimeOffset?> nextOccurrence,
    TimeZoneInfo zone,
    TimeSpan window)
```

Generates a `RecurringEventSeries` by walking `nextOccurrence` from a random window start until `window` elapses. `nextOccurrence` must return a value strictly after its input; returning `null` signals no further occurrences. Throws `InvalidOperationException` after 10,000 non-advancing steps.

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

Biases the window start to just before a DST transition in `RecurringEventSeries.Zone`. Re-walks `NextOccurrence` so `Occurrences` reflects the shifted window. Falls back to the base strategy when no transitions are available.

---

## DateTimeOffset extension methods

Chain after `Strategy.DateTimeOffsets()`.

The limits of the strategy hold, so `Strategy.DateTimeOffsets(min, max).NearMidnight()` stays between `min` and `max`. If no such moment is close to the limits, the method throws an `ArgumentException`.

| Method | Description |
|---|---|
| `.NearMidnight()` | ±30 min of midnight UTC |
| `.NearLeapDay()` | ±1 day of Feb 29 in a leap year |
| `.NearEpoch()` | ±1 hour of Unix epoch, min/max, Y2K38 |
| `.NearDstTransition(TimeZoneInfo? zone)` | ±1 hour of a DST transition |
| `.WithPrecision(TimeSpan precision)` | Truncates to provider precision |
| `.WithStrippedOffset()` | Pairs with offset-stripped (UTC) copy |

### `.NearDstTransition(TimeZoneInfo? zone = null)`

```csharp
Strategy<DateTimeOffset> NearDstTransition(TimeZoneInfo? zone = null)
```

Values within ±1 hour of a DST transition in `zone`. The transitions are between 2020 and 2030, so a seed gives the same values every year. If the strategy has limits outside those years, the transitions within its limits are used. Without a zone, each value uses one from `Strategy.TimeZones(onlyDst: true)`. If `zone` never changes its time, the values stay as they are.

### `.WithPrecision(TimeSpan precision)`

```csharp
Strategy<DateTimeOffset> WithPrecision(TimeSpan precision)
```

Truncates each value to `precision` ticks, matching provider-imposed precision. `precision` must be positive.

### `.WithStrippedOffset()`

```csharp
Strategy<(DateTimeOffset Original, DateTimeOffset Stripped)> WithStrippedOffset()
```

Pairs each value with a copy that has the UTC offset removed (`Offset = Zero`), modelling providers that lose the offset on roundtrip.

---

## DateOnly extension methods

Chain after `Strategy.DateOnlyValues()`. The limits of the strategy hold, and the method throws an `ArgumentException` if no such date is within them.

### `.NearMonthBoundary()`

```csharp
Strategy<DateOnly> NearMonthBoundary()
```

Generates the first or last day of a random month. Without limits, the years are 2000–2099.

### `.NearLeapDay()`

```csharp
Strategy<DateOnly> NearLeapDay()
```

Generates dates within ±1 day of February 29 in a leap year. Without limits, the years are 1970–2400.

---

## TimeOnly extension methods

Chain after `Strategy.TimeOnlyValues()`. The limits of the strategy hold, and the method throws an `ArgumentException` if no such time is within them.

### `.NearMidnight()`

```csharp
Strategy<TimeOnly> NearMidnight()
```

Generates times within 30 seconds of midnight, covering both ends: `[00:00:00, 00:00:30]` and `[23:59:30, TimeOnly.MaxValue]`.

### `.NearNoon()`

```csharp
Strategy<TimeOnly> NearNoon()
```

Generates times within 30 seconds of 12:00:00, in the range `[11:59:30, 12:00:30]`.

### `.NearEndOfDay()`

```csharp
Strategy<TimeOnly> NearEndOfDay()
```

Generates times within 30 seconds of end of day: `[23:59:30, TimeOnly.MaxValue]`.

---

## DateTime extension methods

Chain after `Strategy.DateTimes()`.

### `.WithKinds()`

```csharp
Strategy<(DateTime Value, DateTimeKind Kind)> WithKinds()
```

Pairs each generated `DateTime` with a randomly chosen `DateTimeKind` (`Utc`, `Local`, `Unspecified`), covering all three uniformly. Shrinks toward `Utc`.

---

## Culture and calendar strategies

Filters over `CultureInfo.GetCultures(CultureTypes.SpecificCultures)` keyed on the culture's default `Calendar`. Built on [`Strategy.Cultures()`](strategies.md#strategycultures).

### `Strategy.CulturesByCalendar<TCalendar>()`

```csharp
Strategy<CultureInfo> Strategy.CulturesByCalendar<TCalendar>() where TCalendar : Calendar
```

Samples specific cultures whose default calendar type is exactly `TCalendar`. Match is by reference-equal `Type` (`culture.Calendar.GetType() == typeof(TCalendar)`), not assignment-compatible — `CulturesByCalendar<EastAsianLunisolarCalendar>()` does not include cultures using `JapaneseLunisolarCalendar` or `ChineseLunisolarCalendar`. Compose with `Strategy.OneOf(...)` to cover a calendar hierarchy.

The filtered set is computed on first use and cached per `TCalendar`. Throws `InvalidOperationException` at construction when no specific culture on the current platform has `TCalendar` as its default.

> [!NOTE]
> Available cultures differ across operating systems. On Windows ICU, no specific culture defaults to `HijriCalendar` or `JapaneseCalendar`, so calls for those calendar types throw on Windows. Cross-platform tests should use `Strategy.CulturesNonGregorian()` or guard the call with a platform probe.

### `Strategy.CulturesNonGregorian()`

```csharp
Strategy<CultureInfo> Strategy.CulturesNonGregorian()
```

Samples specific cultures whose default calendar is anything other than `GregorianCalendar`. Useful for surfacing calendar-specific edge cases (Hijri, Hebrew, Japanese-era, Persian, Thai-Buddhist) without naming the calendar type explicitly.

The filtered set is computed on first use. Throws `InvalidOperationException` at construction when no qualifying cultures are present on the current platform.
