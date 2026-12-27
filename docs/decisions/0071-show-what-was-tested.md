# 0071. Show what a property tested

**Date:** 2026-12-27
**Status:** Accepted

## Context

A passing property says nothing about its examples. A test of a search passes when the item is almost never in the list. QuickCheck has `label`, `classify` and `cover` for this, and Hypothesis has `event` and `--hypothesis-show-statistics`. In all of them, people must know the feature and change the test to see anything.

## Decision

- **Log a summary of every passing test.** It has the kinds of values that each argument got, in a few fixed groups. It goes to the logger at the `Information` level, so there is no setting for it. Without a logger, nothing is counted.
- **`Property.Label(label, condition, atLeast)`** counts the examples of one kind. One method covers what `label`, `classify` and `cover` do.
- **Fail only when it is certain.** When the share of a label is below `atLeast`, run more examples, and look again each time their number has doubled. Fail when a label with the wanted share would have a count this low less than once in 10^9 times (the Chernoff bound).
- **Stop after 12,800 examples,** after 10 seconds, or after as long as the first examples took, whichever of the two times is longer. If it isn't certain by then, pass with a warning.
- **A failing example comes first.** The labels are checked after the targeting phase, and extra examples can find a failure too.
- **No effect outside of an example.** `Maximize` throws there. A label only counts, and a test with a `[Sample]` should work with it.

## Consequences

- A test that wants at least 10%, over 1,000 seeds:

| Real share | Fails | Examples on average | Most |
|---|---|---|---|
| 0% | 100% | 200 | 200 |
| 2% | 100% | 615 | 800 |
| 5% | 97.7% | 1,763 | 3,200 |
| 8% | 60.3% | 7,676 | 12,800 |
| 9% | 0.2% | 5,495 | 12,800 |
| 10% | 0% | 1,852 | 12,800 |
| 12% | 0% | 175 | 3,200 |
| 20% | 0% | 100 | 200 |

- A share that is only a little too low often passes. The other way around would make tests flaky.
- On a slow computer, a test can run out of time and pass where it would fail on a fast one. It never fails because of that.
- With an empty test, counting takes about 0.2 microseconds for each example.
- xUnit and MSTest now show Conjecture's messages for every property, as NUnit did.

## Alternatives Considered

- **Compare the share of the 100 examples.** Simple, but a test that wants 10% and gets 12% on average fails for 23% of the seeds.
- **Always run until certain,** as `checkCoverage` of QuickCheck does. It takes 378 examples for a real share of 20%, and 4,916 for 12%, to show that a passing test passes.
- **Only a warning.** Nobody reads the output of a passing test on a build server.
- **A setting to turn the summary off.** It costs almost nothing, and it can be added later.
