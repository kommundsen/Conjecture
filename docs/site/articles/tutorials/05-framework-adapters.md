# Tutorial 5: Framework Adapters

Conjecture works with xUnit v3, NUnit and MSTest. The `[PropertyTest]` attribute and core API are identical across all adapters — only the package name differs.

## Side-by-Side Comparison

# [xUnit v3](#tab/xunit-v3)

```csharp
using Conjecture;

public class MathTests
{
    [PropertyTest]
    public bool Addition_is_commutative(int a, int b) => a + b == b + a;

    [PropertyTest(MaxExamples = 500)]
    public void Abs_is_non_negative(int value)
    {
        Property.Assume(value != int.MinValue);
        Assert.True(Math.Abs(value) >= 0);
    }
}
```

Package: `Conjecture.Xunit.V3`

# [NUnit](#tab/nunit)

```csharp
using Conjecture;
using NUnit.Framework;

public class MathTests
{
    [PropertyTest]
    public bool Addition_is_commutative(int a, int b) => a + b == b + a;

    [PropertyTest(MaxExamples = 500)]
    public void Abs_is_non_negative(int value)
    {
        Property.Assume(value != int.MinValue);
        Assert.That(Math.Abs(value), Is.GreaterThanOrEqualTo(0));
    }
}
```

Package: `Conjecture.NUnit`

# [MSTest](#tab/mstest)

```csharp
using Conjecture;
using Microsoft.VisualStudio.TestTools.UnitTesting;

[TestClass]
public class MathTests
{
    [PropertyTest]
    public void Addition_is_commutative(int a, int b) => Assert.AreEqual(a + b, b + a);

    [PropertyTest(MaxExamples = 500)]
    public void Abs_is_non_negative(int value)
    {
        Property.Assume(value != int.MinValue);
        Assert.IsTrue(Math.Abs(value) >= 0);
    }
}
```

Package: `Conjecture.MSTest`

> **Note:** MSTest requires `[TestClass]` on the class. The other frameworks don't. MSTest also doesn't support properties that return `bool`.

***

## Shared Features

All adapters support the same `[PropertyTest]` properties:

| Property | Type | Default | Description |
|---|---|---|---|
| `MaxExamples` | `int` | 100 | Examples to generate |
| `Seed` | `ulong` | not set (random) | Fixed seed for reproducibility |
| `SaveExamples` | `bool` | `true` | Persist failing examples |
| `DeadlineMilliseconds` | `int` | 0 (none) | Per-example timeout in ms |
| `UseTargeting` | `bool` | `true` | Run a targeting phase after generation |
| `TargetingProportion` | `double` | 0.5 | Fraction of `MaxExamples` budget for targeting |
| `UseCodeConstants` | `bool` | `true` | Try the constants in the code that a test calls |
| `ExplainFailures` | `bool` | `true` | Say in the failure message which other values fail |
| `ReportMultipleBugs` | `bool` | `true` | Look for other bugs after the first failing example |
| `ExportReproduction` | `bool` | `false` | Write a reproduction file on failure |
| `ReproductionPath` | `string` | `.conjecture/repros/` | Folder for reproduction files, from the project folder. Start its name with a dot, or the next build compiles the files too |

All adapters also support:
- `[Example(...)]` — explicit test cases
- `[ExamplesFromMethod("Method")]` — explicit test cases from a method, for records and other types that an attribute can't hold
- `[From<T>]` — custom strategy providers
- `[FromMethod("Method")]` — factory methods
- `Property.Assume(condition)` — filtering
- Automatic strategy resolution from parameter types
- Shrinking

## Setup, Cleanup and Skipping

| | xUnit v3 | NUnit | MSTest |
|---|---|---|---|
| Instance of the test class | A new one for each example | One for all tests in the class | A new one for each example |
| Setup and cleanup, for each example | Constructor, `IAsyncLifetime`, `IDisposable` | `[SetUp]`, `[TearDown]` | `[TestInitialize]`, `[TestCleanup]` |
| Setup and cleanup, once for the class | `IClassFixture<T>` | `[OneTimeSetUp]`, `[OneTimeTearDown]` | `[ClassInitialize]`, `[ClassCleanup]` |
| Skip the whole test | `Assert.Skip` | `Assert.Ignore` | `Assert.Inconclusive` |

Every example starts from the same setup, so what one example changes doesn't affect the next. A property runs 100 examples by default, and more when it shrinks a failure, so a setup of 50 milliseconds adds about 5 seconds to each property. Put slow setup, such as starting a server or a database or creating files, in the setup for the class. With xUnit v3 and NUnit, the test output says so when setup and cleanup take most of a property's time and cost more than a second. The deadline of an example includes its setup and cleanup.

NUnit only makes one instance of the class, so reset its fields in `[SetUp]`, or add `[FixtureLifeCycle(LifeCycle.InstancePerTestCase)]` to get a new instance for each example.

When the cleanup fails, the example fails. When the setup fails with xUnit v3 or NUnit, the whole test fails without a counterexample. MSTest reports it as a failing example.

To skip only the current example, use `Property.Assume`. In NUnit, `Assume.That` does the same.

## Choosing a Framework

The choice is usually dictated by your existing test suite. Conjecture's `[PropertyTest]` tests coexist with your regular `[Fact]`/`[Test]`/`[TestMethod]` tests in the same project.

For a new project without a test framework, choose `Conjecture.Xunit.V3`. It has the most complete support: MSTest, for example, rejects properties that return `bool`.

## Next

[Tutorial 6: Advanced Patterns](06-advanced-patterns.md) — source generators, settings, and the example database.
