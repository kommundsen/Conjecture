# 0074. Let periods touch

**Date:** 2026-12-27
**Status:** Accepted

## Context

ADR 0072 made values equal or close to earlier ones, which finds periods that overlap. A bug that needs one period to end exactly when the next one starts was still missed by most runs. The end is usually not a value of its own, but a start plus a length, so repeating values doesn't hit it.

## Decision

- **Start at the end of an earlier period.** When a number is chosen close to an earlier one, 5 of 16 times it is put at the end of the period that starts there. The number drawn next to that start is the end, or the length.
- **Note what numbers stand for.** The recorded choices don't say whether a number is a date, a duration or a count, so new examples keep a short list of that. Nothing changes in saved examples.
- **Guess the unit of a count.** An integer next to a time counts minutes, hours, days or seconds, and most often minutes.
- **Miss the end on purpose, too.** One in four of these values is inside of the period, and one in eight is one day before or after its end (for dates and integers).
- **Shrink the length and the next start together.** Without this new pass, only 37 of 94 failures shrank to one night, and now all do.

## Consequences

- A seed gives other examples than before.
- Drawing a list of 20 numbers takes about 15% longer (0.2 µs).
- Of 5,000 seeds with 100 examples each, those that found a planted bug:

| Bug | Before | After |
|---|---|---|
| The second booking starts when the first ends, with a date and nights | 39% | 94% |
| Periods touch, with a time and a `TimeSpan` | 2% | 93% |
| Periods touch, with a time and minutes | 2% | 66% |
| Periods touch, with a time and hours | 11% | 46% |
| Periods touch, with a position and a length | 45% | 93% |
| Periods touch, with an end within a week of the start | 15% | 97% |
| Three bookings in a row in a list | 8% | 37% |
| The sum of two integers equals a third | 16% | 61% |

- 36 other planted bugs were measured too. The largest losses are a period inside another one, from 91% to 88% with times and from 84% to 82% with dates, and two periods with the same end, from 35% to 33%.

## Alternatives Considered

- **A strategy for periods.** It only helps people who know that they need it.
- **Repeat equal values less often instead of close ones.** It found touching periods as often, but two identical periods went from 82% to 72%.
- **Only the exact end.** It hid periods inside other ones, from 82% to 76%, and gaps of one day.
