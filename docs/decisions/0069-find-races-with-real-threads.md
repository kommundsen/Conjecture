# 0069. Find race conditions with real threads

**Date:** 2026-12-27
**Status:** Accepted

## Context

Conjecture could test sequences of commands, but not whether a type is safe when several threads use it. State machines ([0015](0015-stateful-testing-model.md)) can't be extended to cover it: `RunCommand` returns the next state and not what the call answered, and each command gets its own immutable state instead of one shared object. Changing that would break every implementation.

Discussion #564 planned a package with a deterministic scheduler, a language for actions, and reference models for channels.

## Decision

Add `Property.ForAllParallel` to Core. The user gives a function that makes a system, a strategy for commands, and a function that runs one. No model is needed: a race condition is a run whose answers no one-at-a-time order of the same commands gives on a new system.

- **Real threads, and many runs.** An example runs up to 100 times or 25 ms. After the first failure, a candidate for shrinking runs up to 200 times or 200 ms. The runner does this, and the engine is unchanged.
- **Two threads with at most four commands each,** so at most 70 orders. Orders keep the sequence of each thread, and a command that finished before another one started comes first.
- **Each command is drawn with a place:** before, after, or one of the threads. The commands stay one flat list, so the shrink pass for command sequences ([0034](0034-command-sequence-shrinking.md)) works on them. "Before" is the simplest place.
- **Two checks before a race is reported.** The orders are tried again with each command on its original thread, because types such as `ConcurrentBag` depend on it. Then one order runs twice, to find answers that aren't repeatable.
- **The message shows the recorded answers.** The example doesn't run again for it, because that run could pass.
- **Hanging** is a failure when no command finishes within `Deadline`, or within 10 seconds. It isn't shrunk, because every attempt can take as long.

## Consequences

- A pass doesn't prove that there is no race, and a machine that is busy with other tests finds fewer. In a trial with seven planted races, 411 of 420 runs found them on an idle machine with four cores, and 13 of 21 with every core taken.
- A seed repeats the commands, but not their timing. Failing examples are not saved for the same reason.
- Bugs that also happen on one thread stay hidden, because the expected answers come from the same code.
- Commands can't wait for each other, because they also run one at a time.
- An exception counts as an answer. If every command throws, the run fails, so that a broken test doesn't pass.

## Alternatives Considered

- **A deterministic scheduler for async code.** It could replay a failure exactly, but it loses control at `ConfigureAwait(false)`, which most libraries use.
- **Rewriting assemblies, as Coyote does.** It gives exact replay and is a project of its own. It can be used next to Conjecture.
- **Comparing only the final state, as CsCheck does.** It misses two callers that get the same answer, and needs equality on the whole system.
- **A model.** More to write, and the real type already gives the expected answers. It can become an overload.
- **Random delays between commands.** They found as many races and took about ten times as long.
