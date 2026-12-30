# How to manage the example database

When a test fails, Conjecture saves the smallest failing example it found, and tries it first in the next run. When a run finds [several failures](find-several-bugs.md), it saves an example of each in the same file.

## Find the saved examples

Each example is a text file next to the source file of its test:

```text
StackTests.cs
StackTests.Push_then_pop.conjecture.txt
```

The name is longer when the file doesn't have the name of the test class, or when the class has several tests with the same name. It then starts with the name of the source file, so editors can still nest it, and ends with a short code: `UnitTest1.StackTests.Push_then_pop-c5f540e3.conjecture.txt`.

The file is there only while the test fails. Fix the bug, run the test, and Conjecture deletes it. You can also delete it yourself.

To keep an input as a permanent regression test, add it as an [`[Example]`](../reference/attributes.md#example). For a record, use [`[ExamplesFromMethod]`](../reference/attributes.md#examplesfrommethod).

## Delete files of renamed or removed tests

If you rename or remove a test while it fails, its file stays behind. No test reads it, so it does no harm, but Conjecture doesn't delete it either.

To find such files, run all tests of the repository, without a filter. A test that passes deletes its own file. So when all tests pass and none are skipped, no test needs the files that are left. In the root folder of the repository, list them and then delete them:

# [Bash](#tab/bash)

```bash
find . -name "*.conjecture.txt"
find . -name "*.conjecture.txt" -delete
```

# [PowerShell](#tab/powershell)

```powershell
Get-ChildItem -Recurse -Force -Filter *.conjecture.txt
Get-ChildItem -Recurse -Force -Filter *.conjecture.txt | Remove-Item
```

---

If a test fails, is skipped, or didn't run, for example because it only runs on Windows, keep its file. The name of the file has the name of the test. A test with a `Seed` or with `SaveExamples = false` doesn't delete its file, so remove such a setting first if it is only temporary.

## Commit the examples or ignore them

Commit them, and CI and your team replay the failures that are still open.

Ignore them, and each developer and each CI run starts fresh. Add this to `.gitignore`:

```gitignore
*.conjecture.txt
```

## Nest the files in your editor

Visual Studio and Rider show the files under their source file, without any setup.

For the file explorer of VS Code, add this to `.vscode/settings.json`:

```json
{
  "explorer.fileNesting.enabled": true,
  "explorer.fileNesting.patterns": {
    "*.cs": "${capture}.*.conjecture.txt"
  }
}
```

## Keep the examples in one folder

Set `ExamplesPath` for the assembly. A relative path starts at the project folder:

```csharp
[assembly: ConjectureSettings(ExamplesPath = ".conjecture/examples/")]
```

The folder then has a folder for each test class. Conjecture also uses `.conjecture/examples/` when it can't find the source file, for example because the tests run on another machine than the build.

## Save no examples

For the whole assembly:

```csharp
[assembly: ConjectureSettings(SaveExamples = false)]
```

For one test:

```csharp
[PropertyTest(SaveExamples = false)]
public bool Stateless_test(int value) => ...;
```

## See also

- [Reference: Settings](../reference/settings.md)
- [How to reproduce a failure](reproduce-a-failure.md)
- [About the saved examples](../explanation/example-database.md)
