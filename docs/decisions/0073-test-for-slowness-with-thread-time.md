# 0073. Test for slowness with the time of the thread

**Date:** 2026-12-27
**Status:** Accepted

## Context

Code with a loop inside a loop passes every test with small inputs. A test that measures time finds it, but fails for good code when the machine is busy. Hypothesis, QuickCheck and FsCheck have nothing for this.

A prototype compared the lowest of five times on the clock for a size and for an eighth of it. With 16 busy threads on 4 cores, 36 of 180 checks of harmless methods (sorting, sets, JSON) failed: a long run gets interrupted, and a short one doesn't.

## Decision

- **`Property.ForAllSizes(items, run, limit)`** takes a strategy for one item. Conjecture makes the arrays, so it can search for the slow ones: random, sorted, reversed and equal items, and small slow inputs with a part repeated.
- **`Growth` is an enum,** `Linear` or `Quadratic`. The limits behind it (powers of 1.5 and 2.5) can change without changing the API.
- **Measure the time that the processor works for the thread:** `clock_gettime` on Linux and macOS, `QueryThreadCycleTime` on Windows, and the clock elsewhere.
- **Compare a large input with up to 64 small ones that have as many items together.** Both take about equally long when the time is linear.
- **Rather miss a slow method than fail a good one.** The lowest time of the large input counts, against the middle time of the small ones. Above the limit, it is measured up to 12 times, and one time below is enough to pass.
- **Exponential time is found on the way up:** two steps in a row above a power of 5, measured twice.

## Consequences

- While 8 or 15 other threads kept 4 cores busy, 0 of 61 tests of harmless methods failed (17 of them with the final settings), each with about 10 kinds of input. Every quadratic method was found. This was on Linux.
- A test takes 0.3 to 1.1 seconds, and 2 to 10 on that busy machine.
- Linear and n log n can't be told apart.
- Waiting and other threads don't count, so asynchronous code can't be tested. An async lambda is refused.
- .NET can't stop a method that never ends. The steps are chosen so that a run should take at most about eight times as long as the one before.
- A regex that explodes needs the right characters. For `^(a+)+$` in the code under test, the characters of its pattern raise the chance from about 4 to 8 of 8 seeds.

## Alternatives Considered

- **Count allocated bytes or comparisons.** Exact, but most quadratic code does neither.
- **Let the test make an input of a given size,** as `size => MakeTree(size)`. It fits every type, but the test must already know which input is slow. An overload can add it later.
- **A number for the limit,** such as `maxPower: 1.5`. It becomes part of the compiled test, and nobody can guess a good one.
