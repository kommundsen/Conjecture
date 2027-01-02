# 0091. Count fewer levels as smaller than fewer choices

**Date:** 2027-01-02
**Status:** Accepted

## Context

The shrinker only keeps an example with fewer choices, or as many and simpler ones. A method inside `Strategy.Compose` that calls itself often stops before it draws the choice to go deeper: `depth > 0 && ctx.Generate(Strategy.Booleans())`. Its deepest parts then take one choice less. A tree with fewer levels can need as many choices as the larger one, or more, so shrinking kept levels such as `(((50+50)+0)+0)`.

## Decision

- An example is smaller if it has fewer values that are inside another value made by the same `Compose` code. Between equal numbers, the old order applies.
- `UseInnerValue` adds the simplest choice where a value that moved out asks for one that it lacks. It only does that for values from `Compose` without noted ends. Where the missing choices can't be seen, at the end of the deepest parts, it tries one to three on each.
- `UseInnerValue` also leaves out a part of a `Compose` value together with the choice to have it, for loops that draw `Booleans()` before each part.

Only `Compose` values count, because built-in recursive strategies already note where they end. Counting them too changed what `Strategy.Recursive` shrinks to, sometimes for the worse.

## Consequences

- Seeds and saved examples give the same values. Only shrinking changes.
- `Compose` cases that already shrank well can take up to about 25% more runs.
- A missing choice is not noticed if it has the same range as the value that follows it.

## Alternatives Considered

- **Change the docs pattern and CON121 to draw before checking the depth:** fixes only code that follows it, and existing tests stay as they are.
- **Only add the missing choices:** the order still rejects the smaller tree, as it has as many choices or more.
