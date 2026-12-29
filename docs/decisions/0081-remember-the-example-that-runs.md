# 0081. Remember the example that runs

**Date:** 2026-12-28
**Status:** Accepted

## Context

A stack overflow ends the process, and no `catch` can stop that. The runner then shows a stack trace, but not the input. The same goes for `Environment.FailFast`, for running out of memory, and for a loop that never ends, which someone has to stop by hand. `Deadline` didn't help with a loop, because it only looked at the time after the example gave its thread back.

## Decision

Write the input of each example to a file right before the test runs with it, and try it again in the next run.

- **A file that is mapped into memory.** Writing takes no system call, and the system keeps the content when the process dies. It costs about 0.25 microseconds per example.
- **The IR nodes, not the text.** Formatting each value would be slow and calls code of the user. A state machine also notes its commands, because its values can't be shown without running it.
- **In the output folder,** `.conjecture/running/`. Git ignores it, and each target framework has its own. A file that nobody asks for is deleted after a week. The process keeps its files locked, so another one can tell whether it is still alive.
- **The next run writes the input to the error output before it tries it.** xUnit, NUnit and MSTest show that output when the process crashes. Several properties can run when a process crashes, so they take turns. The last input on the screen is then the one to blame.
- **It also goes to a file, `crash.txt`,** until the input ends. VSTest hides the error output of xUnit v3 tests, because they run in a process of their own.
- **An example that doesn't end within 30 seconds, or within `Deadline`, fails its test.** One that was stopped by hand before 30 seconds isn't tried again.
- **With a `Deadline`, examples run on a thread of their own,** so that the test can fail while a loop goes on.

## Consequences

- The first crash still shows no input. The second run does.
- The input isn't shrunk, because each try would need a new process.
- A slow example whose process was killed can fail in the next run, until it gets a longer `Deadline`.
- An input that no longer crashes is tested once more as a saved example, so another failure of it is reported and shrunk.
- `SaveExamples = false` turns the files off. They are also off in a browser and under a debugger, where stopping kills the process.

## Alternatives Considered

- **Fail the test in the next run without trying the input.** The process could have been killed for another reason, and the bug could be fixed.
- **Run each property in a process of its own.** It would show and shrink the input at once, but the test frameworks own the process, and fixtures can't move.
- **Always run examples on another thread, with a time limit for all.** Some tests need their own thread, such as those of a user interface or with a `TransactionScope`. Long examples of integration tests are normal.
- **Only the seed.** It is less to write, but shrinking and saved examples have none, and a seed changes with the code.
