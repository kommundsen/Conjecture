# Understanding the example database

## The regression problem in property testing

Property tests run differently every time: each run generates fresh random inputs. This is good for exploration, but bad for regression detection. A test that fails with input `[2, 1]` on Monday might not rediscover that same failure on Tuesday — random generation might take thousands of runs to hit the same region again.

Traditional unit tests have no equivalent problem: you write the failing case as an `[Example]`, and it runs forever. Property tests need something analogous.

## What is saved

When a property test fails, Conjecture saves the smallest failing example it found in a text file next to the test:

```text
# The smallest example that Conjecture found for a failing test. It is deleted when the test passes.
Integer 12 0 4294967295
```

The file doesn't contain the value itself. It contains the choices that the engine made to generate the value: here the number 12, from the range 0 to 4,294,967,295. The strategy turns that into the `int` 6. The same choices always give the same value, as long as the strategy and the version of Conjecture stay the same.

When a run finds [several failures](../how-to/find-several-bugs.md), the file has an example of each, one after the other.

Saving the choices instead of the value has an advantage: it works for every type, also for types that can't be serialized.

## What happens on subsequent runs

1. Before it generates new examples, Conjecture tries the saved example
2. If it still fails, the test fails immediately, and Conjecture tries to shrink the example further
3. If it passes, because you fixed the bug, Conjecture deletes the file and generates new examples

With several saved examples, Conjecture tries them all, and keeps the ones that still fail.

A file therefore means that a failure is still open. To guard against a bug that comes back, add its input as an [`[Example]`](../reference/attributes.md#example), which runs every time.

After an update of Conjecture, or a change to the strategy, the choices can stand for another value. If that value passes, the file is deleted although the bug may still be there. Conjecture then has to find it again, so add an `[Example]` for a failure that you can't fix right away.

## Why text files next to the tests

- **You see them.** A new file beside `StackTests.cs` shows that one of its tests fails.
- **They work with version control.** Each test has its own file, so two people who find different bugs rarely get a merge conflict.
- **They need no dependencies.** Before version 0.34.0, examples were in a SQLite database.

## The version control question

Whether to commit the files is a team decision:

**Commit them** — CI and teammates replay the failures that are still open.

**Ignore them** — Each developer and CI run starts fresh. The downside: a failure that one developer found may take others many runs to find.

## Several target frameworks

A test project with several target frameworks uses the same files for all of them. If a test fails on only one, a run on another may delete its example, and Conjecture has to find it again.

## Interaction with seeds

The saved examples and the `Seed` setting are independent. A test with a `Seed` generates the same examples in every run, and neither reads nor saves an example.

When you fix a bug and remove the `Seed`, the next run tries the saved example, if there is one, to check the fix.

## See also

- [How to manage the example database](../how-to/manage-example-database.md) — configuration where the files are, and version control
- [Reference: Settings](../reference/settings.md) — `SaveExamples`, `ExamplesPath`
- [How to reproduce a failure](../how-to/reproduce-a-failure.md) — seed-based reproduction
