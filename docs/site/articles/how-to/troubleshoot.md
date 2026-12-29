# How to troubleshoot common problems

## Too many examples are rejected

`Where()` tries up to 200 values and then rejects the example. `Property.Assume()` rejects it at once.

**Fix:** Constrain the input range instead of filtering:

```csharp
// Problematic — most ints aren't prime:
Strategy.Integers<int>(2, 1_000_000).Where(IsPrime);

// Better — generate only from a small known set:
Strategy.ElementOf(new[] { 2, 3, 5, 7, 11, 13 });
```

## `ConjectureException`

This exception means that Conjecture stopped the test, not that your property is false. A false property throws `PropertyFailedException` from `Property.ForAll`, and fails the test directly with `[PropertyTest]`.

It's thrown when an example takes longer than `DeadlineMilliseconds`, when more than 200 examples are rejected for each one that is tested (`MaxUnsatisfiedRatio`), when no example gets through at all, or when a [label](see-what-was-tested.md#require-a-share) is too rare. The message has the reason.

It's also thrown when the test itself can't run, such as when a parameter has no strategy, or an `[Example]` or `[ExamplesFromMethod]` doesn't fit the parameters.

**Fix:** Restructure the strategy to generate only valid inputs, or relax the ratio:

```csharp
[assembly: ConjectureSettings(MaxUnsatisfiedRatio = 500)]
```

## `Cannot implicitly convert type 'Task' to 'ValueTask'`

The compiler shows this for `Property.ForAllFaults(faults => ..., ...)` when an argument after the function is wrong, and not the function. Version 0.44.0 moved the exception and the kinds of faults into `FaultOptions`.

**Fix:** pass `new FaultOptions { Exception = ..., Kinds = ... }`, and a token by its name, as in `cancellationToken: token`.

## The test run crashes or never ends

Run it again to see which input did it. See [How to find the input that crashes or hangs a test](find-crashes-and-hangs.md).

## `dotnet test` finds no tests

- **xUnit:** the project uses xUnit v2, such as one from `dotnet new xunit`. Conjecture needs `xunit.v3` 4.x, in [a project of its own](add-to-existing-solution.md#your-solution-uses-xunit-v2).
- **NUnit:** nothing in the project uses NUnit itself. NUnit then skips the project, so put `[TestFixture]` on the test class.
- **MSTest:** the `MSTest` package is older than 4.5.3, or a property returns `bool`, which MSTest doesn't support. The build reports that as [CON114](../reference/analyzers.md#con114-mstest-cant-run-this-property).

See [Quick Start](../quick-start.md) for the commands that make a new test project.

- **xUnit with VSTest, after a wait of a minute:** `No test matches the given testcase filter` or `Xunit.Sdk.TestPipelineException` can also mean that a test ended the process. See [how to find the input](find-crashes-and-hangs.md#when-xunit-runs-with-vstest).

## `dotnet test` stops with an error about VSTest

.NET has two ways to run tests, VSTest and Microsoft.Testing.Platform, and one `dotnet test` can't use both. xUnit v3 uses the second one by default, and xUnit v2 only knows VSTest. The error is one of these:

- `Testing with VSTest target is no longer supported by Microsoft.Testing.Platform on .NET 10 SDK and later`
- `global.json defines test runner to be Microsoft.Testing.Platform. All projects must use that test runner.`

**Fix:** if every test project can use Microsoft.Testing.Platform, choose it in `global.json`:

```json
{
  "test": {
    "runner": "Microsoft.Testing.Platform"
  }
}
```

Otherwise, such as with xUnit v2 in the solution, [use VSTest for the xUnit v3 projects too](add-to-existing-solution.md#change-an-xunit-v3-project-to-vstest).

## The build fails with CA1707

This rule forbids underscores in names, and is an error in projects with strict analyzers. The samples in these docs have underscores because they are common in names of tests. Rename the tests, or put an `.editorconfig` in the folder of the test project:

```ini
[*.cs]
dotnet_diagnostic.CA1707.severity = none
```

## Test is slow

**Too many rejections** — use narrower strategies instead of `Where()`.

**Too many examples** — reduce `MaxExamples` during development, and [test longer in CI](test-longer-in-ci.md).

**Expensive property body** — add a per-example deadline to catch regressions:

```csharp
[PropertyTest(DeadlineMilliseconds = 500)]
public bool Should_be_fast(List<int> items) => ...;
```

**Enable logging** to see rejection counts — adapters auto-wire test output. The summary says how many examples were rejected, such as `Tested 100 examples, and rejected 250 more.` See [How to see what a property tested](see-what-was-tested.md#read-the-summary).

## How do I reproduce a failure?

See [How to reproduce a failure](reproduce-a-failure.md).

## A type has no strategy

The build says which part of the type is the reason, for example that its constructor is private. Write a provider with [`[DefaultStrategy]`](use-source-generators.md#for-all-tests) for that part.

If a test fails with "there is no strategy" although the build has no error, only generic code uses the type. Add [`[assembly: GenerateStrategy<T>]`](use-source-generators.md#use-the-type-in-generic-code-only).

If the example shows `throws the exception below`, the constructor refused a value. [Limit the values](use-source-generators.md#limit-the-values), or fix the constructor.

## Test not discovered by the runner

Check:

- Correct adapter package installed (`Conjecture.Xunit.V3`, `Conjecture.NUnit` or `Conjecture.MSTest`)
- Correct `using` namespace (`using Conjecture;`)
- `[PropertyTest]` attribute applied to the method
- Test class is `public`
- MSTest: test class must also have `[TestClass]`
- Method returns `void`, `Task`, `ValueTask`, `bool`, `Task<bool>`, or `ValueTask<bool>` (MSTest: only the first three)
