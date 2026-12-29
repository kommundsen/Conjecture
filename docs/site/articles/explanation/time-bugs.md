# Why time bugs are easy to miss

Time bugs only show up on some days, in some time zones or on some servers, and rarely on the developer's machine. These are the common kinds, and the strategies that find them.

## Daylight saving time

Most changes happen twice a year:

- In spring, clocks skip an hour, such as from 02:00 to 03:00. A local time of 02:30 doesn't exist on that day.
- In autumn, an hour happens twice. In most of Europe, a local time of 02:30 can then mean two moments.

A job at 02:30 may then not run at all, or run twice. `.NearDstTransition()` generates times around these changes.

## `DateTime.Kind`

A `DateTime` can be `Utc`, `Local` or `Unspecified`. The same date and time with another kind is a different moment, but `==` ignores the kind, so tests don't notice when it's wrong. Many serializers and database libraries lose the kind, or change it. The bug often shows up only when a server is in another time zone.

`Strategy.DateTimes().WithKinds()` generates all three.

## Precision in databases

A database often keeps less than .NET does:

| Scenario | What happens |
|---|---|
| SQL Server `datetime2(3)` | Rounds to milliseconds |
| SQL Server `datetime` | Rounds to about 3 milliseconds, and has no offset |
| PostgreSQL `timestamptz` | Rounds to microseconds, and stores the moment without its offset |
| MySQL `datetime` without a precision | Rounds to seconds, and has no offset |

So the value that you read back isn't the one that you wrote. `.WithPrecision(...)` generates values with the precision of the database, and `.WithStrippedOffset()` shows what happens when the offset gets lost.

## Clocks that disagree

Two servers never have exactly the same time. The difference is usually some milliseconds, and sometimes much more. Code goes wrong when it sorts events by the time of different servers, or expects that a clock never goes back.

`Strategy.SkewedClocks(count, maxSkew, create)` generates clocks that disagree. `Strategy.ClocksWithAdvances(advanceCount, maxJump, create, allowBackward: true)` generates a clock and steps to move it by, also backward. `create` makes the clock, such as `start => new FakeTimeProvider(start)`.

## Other calendars

Some cultures don't use the Gregorian calendar by default:

- **Hijri and Umm al-Qura:** a year has about 354 days.
- **Hebrew:** a leap year has 13 months.
- **Japanese:** the year starts again at 1 with each era.
- **Persian:** the year starts in March.
- **Thai Buddhist:** the year is 543 higher.

So a date that is written with the user's culture and read with the invariant one can end up in a different year. `culture.Calendar.AddMonths` can also give a different date from `DateTime.AddMonths`, and throws an `ArgumentOutOfRangeException` for dates that the calendar doesn't support. For the Persian calendar, those are all dates before 22 March 622.

`Strategy.CulturesNonGregorian()` and `Strategy.CulturesByCalendar<TCalendar>()` generate such cultures.

## What the strategies don't cover

There are no strategies for the types of NodaTime. You can make them from `DateTimeOffset` and the others with `Select`.

`.NearDstTransition()` uses the changes from 2020 to 2030. For other years, use it on `Strategy.DateTimeOffsets(min, max)`. For a day that a country skipped, such as 30 December 2011 in Samoa, use `Strategy.DateTimeOffsets(min, max)` around it.

## See also

- [How to test DST-sensitive code](../how-to/test-dst-sensitive-code.md)
- [How to test DateTime.Kind safety](../how-to/test-datetime-kind-safety.md)
- [How to test DateOnly and TimeOnly boundary conditions](../how-to/test-dateonly-timeonly-boundaries.md)
- [How to test DB provider DateTimeOffset precision](../how-to/test-datetimeoffset-precision.md)
- [How to test recurring event schedules across DST](../how-to/test-recurring-events-across-dst.md)
- [Reference: Time strategies](../reference/time-strategies.md)
