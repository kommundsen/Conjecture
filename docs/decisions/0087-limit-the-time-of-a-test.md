# 0087. Limit the time of a test

**Date:** 2026-12-30
**Status:** Accepted

## Context

In a project where one example takes 1 to 3 seconds, a failing test with `MaxExamples` between 10 and 40 took 35 seconds. The only limits were `Deadline`, for one example, and a fixed minute for shrinking. The project lowered `MaxExamples`, which doesn't limit shrinking at all.

## Decision

`ConjectureSettings.TimeLimit`, and `TimeLimitSeconds` on the attributes, limit the time of the whole test. There is no limit by default.

- **One limit for everything,** not one for testing and one for shrinking. People know how long a test may take, and not how that time is best shared.
- **A test without a failure passes, with a warning.** The warning has the number of examples and `MaxExamples`. A slow computer would otherwise fail a test of correct code. When every example was rejected, nothing was tested, so the test fails.
- **At least one example runs,** as with `Duration`.
- **After a failure, the search for other bugs gets at most half of the time that is left.** Otherwise it could leave none for shrinking.
- **Shrinking still stops after a minute.** A limit should never make a test take longer.
- **An example that runs isn't stopped.** .NET can't stop a thread. `Deadline` is there for examples that don't end.
- **The limit wins over `Duration` in the code, but `CONJECTURE_DURATION_SECONDS` turns it off.** The variable is there to run longer without changing the code, and a limit for the usual run would quietly undo that.
- **A property inside another one ends with the outer one.** Its own examples are part of the outer test.

## Consequences

- A test can pass with few examples on a slow computer. The test output of a test that passes is hidden by default, so the warning also goes where each framework shows warnings: `TestContext.AddWarning` in xUnit v3, `TestContext.Error` in NUnit and `TestContext.DisplayMessage` in MSTest. `dotnet test` with Microsoft.Testing.Platform still hides it.
- A test takes longer than its limit by up to one example, or with a `Deadline` by the time that an example gets after it. The first example gets 30 seconds, for .NET to compile the code, but not past the limit. It always gets the 5 seconds of the other examples, so that a slow computer doesn't fail correct code.
- With the same seed, a faster computer tests more examples. A failure still repeats with its seed, but may need a longer limit.
- Inputs from `[Example]` always run first and don't count, because someone chose them.

## Alternatives Considered

- **Fail when the time is up before `MaxExamples`.** It would fail correct code on a busy build server. It could be added later as a setting of its own.
- **Make the minute for shrinking public.** It doesn't limit the examples before the failure, and two settings would have to be added up.
- **Let `Duration` limit shrinking too.** It makes a test run longer. As an upper limit for shrinking it would have two meanings, and a long run at night needs no limit for shrinking of the same length.
- **The `Timeout` of the test framework.** It ends the test without showing the failing example.
