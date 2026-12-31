# How to troubleshoot common problems

## `dotnet test` finds no tests

- **xUnit:** the project uses xUnit v2, such as one from `dotnet new xunit`. Conjecture needs `xunit.v3` 4.x, in [a project of its own](add-to-existing-solution.md#your-solution-uses-xunit-v2).
- **NUnit:** nothing in the project uses NUnit itself. NUnit then skips the project, so put `[TestFixture]` on the test class.
- **MSTest:** the `MSTest` package is older than 4.5.3, or a property returns `bool`, which MSTest doesn't support. The build reports that as [CON114](../reference/analyzers.md#con114-mstest-cant-run-this-property).
- **xUnit with VSTest, after a wait of a minute:** `No test matches the given testcase filter` or `Xunit.Sdk.TestPipelineException` can also mean that a test ended the process. See [how to find the input](find-crashes-and-hangs.md#when-xunit-runs-with-vstest).

If only one test is missing, check that its class is `public`, that MSTest classes have `[TestClass]`, and that the method returns [a type that works](../reference/attributes.md#propertytest).

## `dotnet test` stops with an error about VSTest

.NET has two ways to run tests, VSTest and Microsoft.Testing.Platform, and one `dotnet test` can't use both. xUnit v3 uses the second one by default, and xUnit v2 only knows VSTest. The error is one of these:

- `Testing with VSTest target is no longer supported by Microsoft.Testing.Platform on .NET 10 SDK and later`
- `global.json defines test runner to be Microsoft.Testing.Platform. All projects must use that test runner.`

If every test project can use Microsoft.Testing.Platform, choose it in `global.json`:

```json
{
  "test": {
    "runner": "Microsoft.Testing.Platform"
  }
}
```

Otherwise, such as with xUnit v2 in the solution, [use VSTest for the xUnit v3 projects too](add-to-existing-solution.md#change-an-xunit-v3-project-to-vstest).

## The build shows NU1107, NU1605 or NU1608

The solution has several versions of Conjecture. `Conjecture.Xunit.V3`, `Conjecture.NUnit` and `Conjecture.MSTest` only work with exactly the same version of `Conjecture.Core`, also when another project brings a newer one. An older one from another project is fine, because NuGet then takes the newer one for both. Use one version for all Conjecture packages.

With NU1107, NuGet says to add the newer `Conjecture.Core` to the test project. Don't do that: the error only becomes a warning, and the tests can still fail.

## The build fails with CA1707

This rule forbids underscores in names. Rename the tests, or put an `.editorconfig` in the folder of the test project:

```ini
[*.cs]
dotnet_diagnostic.CA1707.severity = none
```

## The test run crashes or never ends

Run it again to see which input did it. See [How to find the input that crashes or hangs a test](find-crashes-and-hangs.md).

## A type has no strategy

The build says which part of the type is the reason, for example that its constructor is private. Write a provider with [`[DefaultStrategy]`](use-source-generators.md#for-all-tests) for that part.

If a test fails with "there is no strategy" although the build has no error, only generic code uses the type. Add [`[assembly: GenerateStrategy<T>]`](use-source-generators.md#use-the-type-in-generic-code-only).

If the example shows `throws the exception below`, the constructor refused a value. [Limit the values](use-source-generators.md#limit-the-values), or fix the constructor.

## Too many examples are rejected

`Where` tries up to 200 values and then rejects the example. `Property.Assume` rejects it at once. Generate only values that fit instead:

```csharp
// Slow: most ints aren't prime
Strategy.Integers<int>(2, 1_000_000).Where(IsPrime);

// Better: pick from a list
Strategy.ElementOf(new[] { 2, 3, 5, 7, 11, 13 });
```

If you can't, allow more. The default is 200 rejected examples for each one that is tested:

```csharp
[assembly: ConjectureSettings(MaxUnsatisfiedRatio = 500)]
```

## `ConjectureException`

Conjecture stopped the test. It doesn't mean that your property is false. The message has the reason:

- An example took longer than the deadline.
- [Too many examples were rejected](#too-many-examples-are-rejected), or all of them.
- A [label](see-what-was-tested.md#require-a-share) is too rare.
- The test can't run, for example because an `[Example]` doesn't fit the parameters.

## CS0029: Cannot implicitly convert type 'Task' to 'ValueTask'

```text
error CS0029: Cannot implicitly convert type 'System.Threading.Tasks.Task' to 'System.Threading.Tasks.ValueTask'
error CS1662: Cannot convert lambda expression to intended delegate type because some of the return types in the block are not implicitly convertible to the delegate return type
```

The compiler shows these for `Property.ForAllFaults(faults => ..., ...)` when an argument after the function is wrong, and not the function. Pass `new FaultOptions { Exception = ..., Kinds = ... }`, and a token by its name, as in `cancellationToken: token`.

## A test is slow

- Many examples are rejected. The [test output](see-what-was-tested.md#read-the-summary) says how many, such as `Tested 100 examples, and rejected 250 more.`
- The setup is slow. It [runs for each example](../tutorials/05-framework-adapters.md#setup-cleanup-and-skipping).
- The code itself is slow. Lower `MaxExamples`, and [test longer in CI](test-longer-in-ci.md).
