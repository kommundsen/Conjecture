# How to export counterexamples to files

Conjecture can write a failing example to a file with a test, for example to download it from CI or to send it to someone.

## Turn it on

For one test:

```csharp
[PropertyTest(ExportReproduction = true)]
public bool My_property(int value) => value < 1000;
```

For all tests:

```csharp
[assembly: ConjectureSettings(ExportReproduction = true)]
```

## Configure the output path

The files go to `.conjecture/repros/` in the project folder of the tests. To use another folder:

```csharp
[assembly: ConjectureSettings(
    ExportReproduction = true,
    ReproductionPath = ".repros/")]
```

A relative path starts at the project folder. If the folder is inside the project, start its name with a dot. Otherwise the next build compiles the files too, and a file with a `TODO` may not build. Add the folder to `.gitignore` if you don't want to commit the files.

## What is in the file

The name has the test class, the method and the time:

```text
.repros/
  MyTests_My_property_20260509143000.cs
```

When a run finds [several failures](find-several-bugs.md), each has its own file. The names of the other ones end with a number, such as `_2`.

The file has a test with the failing values:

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

Copy it into your test project to run it. A `TODO` comment marks what you have to fill in:

- A value that can't be written as code. The file has `default!` there.
- The parameters of the constructor of your test class, such as `ITestOutputHelper`.

Types that are `private` can't be used from the file.

When a strategy or the invariant of a state machine throws, there are no values to call the property with. The file then only has comments, with the values so far, the steps, the exception and the seed.

## Save the files in CI

In GitHub Actions:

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

- [Reference: Settings](../reference/settings.md)
- [How to reproduce a failure](reproduce-a-failure.md)
