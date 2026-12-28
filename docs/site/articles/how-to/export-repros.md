# How to export counterexamples to files

When a property test fails and is shrunk, Conjecture can write the minimal counterexample to a file. This is useful for saving reproducers as CI artifacts, sharing failures with teammates, or feeding them to other tools.

## Enable export

Set `ExportReproduction = true` in settings:

```csharp
[PropertyTest(ExportReproduction = true)]
public bool My_property(int value) => value < 1000;
```

Or at the assembly level to export all failures:

```csharp
[assembly: ConjectureSettings(ExportReproduction = true)]
```

## Configure the output path

By default, repros are written to `.conjecture/repros/` in the project folder of the tests. Override with `ReproductionPath`:

```csharp
[PropertyTest(ExportReproduction = true, ReproductionPath = ".repros/")]
public bool My_property(int value) => value < 1000;
```

Or assembly-wide:

```csharp
[assembly: ConjectureSettings(
    ExportReproduction = true,
    ReproductionPath = ".repros/")]
```

A relative path starts at the project folder, as `ExamplesPath` does. Start the name of the folder with a dot, as above. In any other folder inside the project, the next build compiles the files as well, and a file with a `TODO` may not build. Add the folder to `.gitignore` if you don't want to commit the files.

## Output format

Each exported file is named after the test class, the method and the time of the failure:

```text
.repros/
  MyTests_My_property_20260509143000.cs
```

When a run finds [several failures](find-several-bugs.md), each has its own file. The names of the other ones end with a number, such as `_2`.

The file contains a test that calls the property with the shrunk values. For the property above:

```csharp
// Seed: 0xDEADBEEF

using MyProject.Tests;
using System;
using Xunit;

public class MyTests_My_property_20260509143000
{
    [Fact]
    public void Counterexample()
    {
        int value = 1000;
        Assert.True(new MyTests().My_property(value));
    }
}
```

Copy the file into your test project to run it. It also writes records, collections, tuples and other objects that their constructor and public properties can make. Two things need your help, and a `TODO` comment marks them:

- A value that can't be written as code. The file has `default!` in its place.
- A test class whose constructor has parameters, such as `ITestOutputHelper`.

Types that are `private` can't be used from the file.

When a strategy or the invariant of a state machine throws, there are no values to call the property with. The file then has only comments: the values up to that point, the steps of the state machine, the exception, and the seed that repeats the failure.

## CI artifact example

In a GitHub Actions workflow:

```yaml
- name: Run tests
  run: dotnet test

- name: Upload repros
  if: failure()
  uses: actions/upload-artifact@v4
  with:
    name: conjecture-repros
    path: tests/MyProject.Tests/.repros/
    include-hidden-files: true
```

`include-hidden-files` is needed because the name of the folder starts with a dot.

## See also

- [Reference: Settings](../reference/settings.md) — `ExportReproduction`, `ReproductionPath`
- [How to reproduce a failure](reproduce-a-failure.md) — pin a seed to replay a failure
