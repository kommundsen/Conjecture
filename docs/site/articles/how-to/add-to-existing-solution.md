# How to add Conjecture to an existing solution

Conjecture needs .NET 10 or later in the test project. The code under test can target an older version, as long as a .NET 10 project can reference it.

| Your tests use | What to do |
|---|---|
| xUnit v3, version 4.x | Add the package `Conjecture.Xunit.V3` to the test project |
| NUnit 4, version 4.5.1 or later, or NUnit 5 | Add the package `Conjecture.NUnit` to the test project |
| MSTest 4, version 4.5.3 or later | Add the package `Conjecture.MSTest` to the test project |
| xUnit v2 | Add a second test project, as described below |

`[PropertyTest]` methods can be in the same class as your other tests.

## Your solution uses xUnit v3

If no project uses xUnit v2, run the tests with Microsoft.Testing.Platform. When a test ends the process, such as with a stack overflow, it shows the stack trace, and in the next run [the input](find-crashes-and-hangs.md#when-the-process-crashes). VSTest hides both for xUnit v3.

Use the package `xunit.v3`, and put this in `global.json`:

```json
{
  "test": {
    "runner": "Microsoft.Testing.Platform"
  }
}
```

## Your solution uses xUnit v2

Conjecture doesn't support xUnit v2. You don't have to move your tests: add a project with xUnit v3 for the property tests, and keep the other ones as they are. In the folder of the solution:

```bash
dotnet new install xunit.v3.templates
dotnet new xunit3 -n MyProject.PropertyTests --test-runner vstest
dotnet sln add MyProject.PropertyTests
dotnet add MyProject.PropertyTests package Conjecture.Xunit.V3
dotnet add MyProject.PropertyTests reference MyProject
dotnet test
```

Don't leave out `--test-runner vstest`. xUnit v2 needs VSTest, and `dotnet test` can't mix it with Microsoft.Testing.Platform, which the template chooses otherwise. It also writes that choice to `global.json`, and then `dotnet test` refuses to run the xUnit v2 projects.

When a property ends the test process, VSTest doesn't show why. [Conjecture writes the input to a file](find-crashes-and-hangs.md#when-xunit-runs-with-vstest) for that case.

Then write a property, as in the [Quick Start](../quick-start.md#2-write-a-property-test).

## Change an xUnit v3 project to VSTest

An xUnit v3 project that you already have can stop `dotnet test` with `Testing with VSTest target is no longer supported by Microsoft.Testing.Platform`. To run it together with xUnit v2:

1. In the folder of the test project, replace the package `xunit.v3` or `xunit.v3.mtp-v2` with `xunit.v3.mtp-off`, and add the two packages that VSTest needs:

   ```bash
   dotnet remove package xunit.v3
   dotnet add package xunit.v3.mtp-off
   dotnet add package xunit.runner.visualstudio
   dotnet add package Microsoft.NET.Test.Sdk
   ```

2. If `global.json` has `"runner": "Microsoft.Testing.Platform"`, remove it.

When no project uses xUnit v2 anymore, you can go back to `xunit.v3` and [choose Microsoft.Testing.Platform](troubleshoot.md#dotnet-test-stops-with-an-error-about-vstest).

## See also

- [How to install Conjecture](install.md)
- [How to troubleshoot common problems](troubleshoot.md)
