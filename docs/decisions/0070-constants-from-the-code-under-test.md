# 0070. Try constants from the code under test

**Date:** 2026-12-27
**Status:** Accepted

## Context

A bug at one value, such as `size == 4096`, is almost never found by chance. In a trial of 100 examples, 2% of the seeds found it. Edge cases don't help, because the value is not special outside of that code. Hypothesis reads such constants from the source files of the project and tries them.

## Decision

Read the constants from the compiled code before a test runs, and use them for one in eight values. `UseCodeConstants` turns it off. It is on by default.

- **Only code that the test can reach.** Start at the test method and follow the calls, with the implementations of interfaces and virtual methods. All constants of the assembly together dilute too much: they raised 2% to 10%, and the reachable ones to 97%.
- **Near constants first.** Half of the choices are for the methods nearest to the test, a quarter for the next ones, and so on.
- **Only projects of the solution,** which the build lists as `project` in the `.deps.json` file. Packages have their own tests.
- **Not the test.** Constants there are mostly expected values and limits that the test sets on its own input. Numbers of hash codes, texts of exceptions and the numbers -2 to 2 are left out too.
- **A seed changes as little as possible.** Each choice takes one random number, whether there is a constant or not. The constant is the one with the highest hash of that number and itself, so a new constant only changes the values that become it.
- **Reading must never fail a test.** If code can't be read, there are no constants.
- **Reflection only.** `MethodBody.GetILAsByteArray` gives the instructions, so there is no new dependency.

## Consequences

- A seed depends on the code under test. Saved examples keep the choices, and don't.
- Of 300 seeds with 100 examples each, those that found a planted bug:

| Bug | Without | With |
|---|---|---|
| `int` equal to 4096 | 2% | 97% |
| One case of a `switch` with six | 0% | 62% |
| `decimal` equal to 249.95 | 0% | 100% |
| Text equal to `"REFUND"` | 0% | 100% |
| Date equal to 2024-02-29 | 0% | 98% |
| Gap between two ranges | 0% | 75% |
| `int` equal to 4096, next to a call to a parser | 2% | 88% |
| One case of a `switch`, behind a call to a parser | 0% | 39% |
| Two constants at the same time | 0% | 4% |

- Bugs that were found before are found as often: `int.MinValue`, a limit of 1000, and two equal numbers.
- Reading takes a few milliseconds per test, stops after 5000 methods, and happens once. The time per example doesn't change measurably.
- Trimmed or ahead-of-time compiled code has no instructions to read, so it has no constants.

## Alternatives Considered

- **All constants of the assembly.** Simpler, and too diluted, as above.
- **Reading source files, as Hypothesis does.** They aren't always there when a compiled test runs, and it needs a parser.
- **A source generator.** It sees one project at a time, and not the code in the others.
- **Watching comparisons while the code runs.** It would also find computed values, and needs rewritten assemblies.
- **Off by default.** Few people would find the setting, and bugs like these are why people use a tool like this.
