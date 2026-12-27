# 0072. Try related values, and parts of texts from the code

**Date:** 2026-12-27
**Status:** Accepted

## Context

In a realistic project, properties missed two planted bugs. A check for overlapping bookings was wrong when one booking was inside another, and two random dates are almost never that close. A CSV writer forgot to quote line breaks, and default strings never had one. Edge cases (values that are special on their own) and code constants (ADR 0070, whole values) don't cover bugs like these, which need two values that fit each other, or a text with something special inside.

## Decision

- **Repeat or stay close to an earlier value.** In half of the examples, every other value that has an earlier one with the same limits is equal or close to it. All numbers, dates, times and texts do this. The other half of the examples has no such values, so that bugs that need many different values are still found.
- **Recognize earlier values by their recorded limits.** Strategies don't need to know each other, and nothing extra is stored. A value from another strategy with the same limits can be taken too, which does no harm.
- **Mix parts from the code into texts.** In one of eight strings, a third of the characters start a text or a character that the code under test uses, such as `**` or `<`.
- **Default strings have line breaks and tabs,** as three more characters next to the letters of other languages. Other control characters stay out, because text from people rarely has them.
- **Shrink related values together.** A new pass lowers two numbers by the same amount. Without it, two overlapping bookings took 7,400 runs to shrink, and now 91.

## Consequences

- A seed gives other examples than before.
- Drawing a list of 20 numbers takes about 20% longer (0.2 µs). Single values and texts take as long as before.
- Of 1,000 seeds with 100 examples each, those that found a planted bug:

| Bug | Before | After |
|---|---|---|
| A period inside another one | 21% | 84% |
| Two equal integers | 57% | 100% |
| Two times on the same day | 45% | 100% |
| Two texts that differ only in case | 1% | 95% |
| A text that starts with the other one | 16% | 88% |
| `**` twice in a text | 2% | 100% |
| A CSV writer that forgets line breaks | 0% | 100% |
| `Trim(' ')` instead of `Trim()` | 0% | 100% |

- 24 bugs that need one special value are found as often as before, within 1%.
- Some bugs that need unrelated values are found less often: a small number with one close to the maximum went from 44% to 35%, and a list of 20 or more different integers from 31% to 17%.
- Tests for code that only takes one line of text have to ask for printable characters.

## Alternatives Considered

- **A strategy for periods.** It only helps people who know that they need it.
- **Related values in every example,** at half the rate. It finds the same bugs about as often, and hides more of those that need different values.
- **All control characters by default.** They would make most failures hard to read, for bugs that are rare in practice.
