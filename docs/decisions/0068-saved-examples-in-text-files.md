# 0068. Saved examples in text files

**Date:** 2026-12-26
**Status:** Accepted

## Context

Conjecture saved failing examples in a SQLite database ([0012](0012-example-database-format.md)). `Microsoft.Data.Sqlite` was the only dependency of Core with native code, and brought a security update with it. Few people could use what it gave: the file ended up under `bin/`, it couldn't be reviewed or merged, and a test never has more than one saved example.

Committing the examples, as [0024](0024-example-database-and-seed-reproduction-strategy.md) recommends, took extra setup.

## Decision

Save each example in its own text file, next to the source file of its test: `StackTests.Push_then_pop.conjecture.txt` beside `StackTests.cs`. The file has one line per IR node, and is deleted when the test passes.

- The `[PropertyTest]` attributes get the path of the source file from `[CallerFilePath]`. CI builds replace the start of that path with `/_/`, so Conjecture then looks for the rest of it in the folders above the test assembly.
- The class is in the name when it isn't the class the file is named after, for example for an inherited test. Then, and for overloads, the name ends with a short hash.
- `buildTransitive/Conjecture.Core.targets` sets `DependentUpon`, so that Visual Studio and Rider nest the files.
- With `ExamplesPath`, or without a source file, examples get a folder per class instead: `.conjecture/examples/MyApp.Tests.StackTests/Push_then_pop-1a2b3c4d.conjecture.txt`. A relative path starts at the project folder.

## Consequences

- Core has no native dependencies.
- A failing test adds a file to the project. It can be committed, so that CI and others replay it, or ignored with `*.conjecture.txt`.
- Two people who find different bugs don't get a merge conflict, unless it is in the same test.
- Runs for several target frameworks share the files. If a test fails on only one of them, a run on another can delete its example. It must then be found again.
- When a test is renamed or removed while it fails, its file stays behind. Conjecture doesn't delete it, because one test run can't know whether the file belongs to a test in another project, or to one that a filter left out. After a run of all tests where all pass and none are skipped, every file that is left can go. The docs have the command.
- Examples saved by earlier versions are not read.

## Alternatives Considered

- **A folder for all examples, `.conjecture/examples/`.** It keeps the source folders clean, but the examples are far from their tests and easy to forget. It remains as the fallback.
- **One file per test class.** Tests in one class would cause merge conflicts, and test runs in parallel would overwrite each other's examples.
- **Binary files.** Smaller, but no one could review them, and Git couldn't show a difference.
