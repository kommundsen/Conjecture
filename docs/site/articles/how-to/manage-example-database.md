# How to manage the example database

When a test fails, Conjecture saves the smallest failing example it found, and tries it first in the next run. When a run finds [several failures](find-several-bugs.md), it saves an example of each in the same file.

> [!NOTE]
> For background on why the examples are saved and what the files contain, see [Understanding the example database](../explanation/example-database.md).

## Find the saved examples

Each example is a text file next to the source file of its test:

```text
StackTests.cs
StackTests.Push_then_pop.conjecture.txt
```

The name is longer when the file doesn't have the name of the test class, or when the class has several tests with the same name. It then starts with the name of the source file, so editors can still nest it, and ends with a short code: `UnitTest1.StackTests.Push_then_pop-c5f540e3.conjecture.txt`.

The file is there only while the test fails. Fix the bug, run the test, and Conjecture deletes it. You can also delete it yourself.

To keep an input as a permanent regression test, add it as an [`[Example]`](../reference/attributes.md#example). For a record, use [`[ExamplesFromMethod]`](../reference/attributes.md#examplesfrommethod).

## Commit the examples or ignore them

**Commit them**, and CI and your team replay the failures that are still open.

**Ignore them**, and each developer and each CI run starts fresh. Add this to `.gitignore`:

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

- [Reference: Settings](../reference/settings.md) — `SaveExamples`, `ExamplesPath`
- [How to reproduce a failure](reproduce-a-failure.md)
