# 0084. Try a slow example again

**Date:** 2026-12-29
**Status:** Accepted

## Context

An example that took longer than `Deadline` failed the test at once. On a busy computer, the system can hold up any thread for seconds. A test of small files with a deadline of 2 seconds failed once that way, and the same input passed twice afterwards. Such a failure costs trust, and the docs recommend a deadline for damaged files.

## Decision

- **Wait longer for an example that misses its deadline:** as long again, and at least 5 seconds. (It was 1 second in 0.45.0, and a busy computer held up a test for longer. Since the version after 0.47.0, it is at least 30 seconds for the first example, for which .NET also loads and compiles the code.) If it still runs then, the test fails, because it probably never ends.
- **If it ends, try the same input once more.** The test fails only when that also takes too long. The message has both times.
- **If the second try is fast enough,** the test goes on and writes a warning. (Since the version after 0.46.0, the first example gets no warning. It is often slower, because .NET compiles the code for it, and there is nothing to do about that.)
- **An input that ended an earlier test process** gets the same extra time.

## Consequences

- A loop that never ends fails the test after twice the deadline, or 5 seconds more for a short one. In the first example, it takes 30 seconds more.
- Code that is slow only the first time, such as one that fills a cache, passes. There is a warning if it isn't the first example.
- On a computer that is busy all the time, both tries can take too long. A longer deadline helps then.

## Alternatives Considered

- **Try again right away, without waiting.** .NET can't stop a loop, so two of them would then keep two processors busy.
- **Measure the time of the processor.** It doesn't count waiting for a file, a lock or a network, which a deadline should find too.
- **Only say in the message that the computer may be busy.** The test would still fail for no reason.
