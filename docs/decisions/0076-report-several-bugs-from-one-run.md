# 0076. Report several bugs from one run

**Date:** 2026-12-28
**Status:** Accepted

## Context

A run stopped at the first failing example. A bug that is common hides the rare ones, until it is fixed. When the bug is in a library, that can take months, and the test then needs a list of bugs to skip that is written by hand.

Hypothesis reports several bugs by default (`report_multiple_bugs`). It has no way to skip a known one, other than `assume`.

## Decision

- **Go on after the first failure.** The rest of `MaxExamples` runs, for at most 5 seconds, until there are 5 different failures. Failures that shrinking runs into count too, because they are often on small inputs that are rarely generated.
- **`FailureOrigin` tells failures apart,** as it already did for shrinking: the types of the exceptions, and the places in the user's code that they come from. The earlier failures run again when only the place differs, because the runtime can move it when it optimizes the code.
- **Failures that look the same are one failure,** even at different places in one statement: the same exception, through the same methods. In `(decimal)a + (decimal)b`, each cast was a failure of its own, with identical stack traces. Different calls in one statement still count separately, and so do two statements on one line. (Added after 0.43.0.)
- **They share the time for shrinking,** so that a failing test takes no more than a minute, as before.
- **Save an example of each,** in one file. Otherwise the ones that are left are forgotten when the first bug is fixed.
- **On by default,** with `ReportMultipleBugs` to turn it off. Defaults can't change after 1.0.
- **`Property.KnownBug(description, condition)`** and an overload that looks at the exception. A failure that matches rejects the example, so shrinking never ends on it either.
- **A known bug that no longer fails is only reported in the summary.** Failing the test would make it depend on chance whether the bug came up.
- **The summary also goes to the output of a `[Fact]`, `[Test]` or `[TestMethod]`.** It went nowhere without a logger, so nobody saw that a bug was fixed. (Added after 0.42.0.)
- **With `ForAllFaults`, a known bug skips one fault and not the example.** A bug at one call often fails every example, so rejecting them would leave nothing to test.

## Consequences

- A failing test takes up to 5 seconds longer. With fast code it is a few milliseconds.
- One bug that throws different exceptions looks like several, so the message speaks of failures and not of bugs.
- Two bugs that break the same assertion look like one. `KnownBug` with a condition separates them.
- The inner exception of `PropertyFailedException` is still the first failure. The message has the exceptions of the other ones.
- `ForAllParallel` stops at the first failure, because a race doesn't show in every run. `ForAllSizes` doesn't run examples.

## Alternatives Considered

- **An attribute, `[KnownBug(typeof(FormatException))]`.** It doesn't work for `Property.ForAll`, and it can't look at the input. In a round trip, every bug fails the same assertion, so only the input tells them apart.
- **`Property.Assume`.** It skips inputs that would pass too, and never tells that the bug is fixed.
- **Skip by the origin of a failure,** copied from the message. It changes with every edit of the test.
- **An `AggregateException` as the inner exception.** Code that looks at the inner exception would break, and test frameworks would show the first failure twice.
