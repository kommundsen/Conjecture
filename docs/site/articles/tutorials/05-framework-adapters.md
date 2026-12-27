# Tutorial 5: Framework Adapters

Conjecture works with xUnit v3, NUnit and MSTest. The `[PropertyTest]` attribute and core API are identical across all adapters — only the package name and attribute namespace differ.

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
| `ExportReproduction` | `bool` | `false` | Write a reproduction file on failure |
| `ReproductionPath` | `string` | `.conjecture/repros/` | Output directory for reproduction files |

All adapters also support:
- `[Example(...)]` — explicit test cases
- `[From<T>]` — custom strategy providers
- `[FromMethod("Method")]` — factory methods
- `Property.Assume(condition)` — filtering
- Automatic strategy resolution from parameter types
- Byte-stream shrinking

## Setup, Cleanup and Skipping

| | xUnit v3 | NUnit | MSTest |
|---|---|---|---|
| Instance of the test class | One for all examples | One for all examples | A new one for each example |
| Setup and cleanup | Once (constructor, `IAsyncLifetime`, `IDisposable`) | Once (`[SetUp]`, `[TearDown]`) | For each example (`[TestInitialize]`, `[TestCleanup]`) |
| Skip the whole test | `Assert.Skip` | `Assert.Ignore` | `Assert.Inconclusive` |

With xUnit v3 and NUnit, a field that one example changes keeps its value in the next. Create what an example changes inside the test method. MSTest always makes a new instance when it calls a test method, so expensive setup belongs in `[ClassInitialize]` there.

To skip only the current example, use `Property.Assume`. In NUnit, `Assume.That` does the same.

## Choosing a Framework

The choice is usually dictated by your existing test suite. Conjecture's `[PropertyTest]` tests coexist with your regular `[Fact]`/`[Test]`/`[TestMethod]` tests in the same project.

For a new project without a test framework, choose `Conjecture.Xunit.V3`. It has the most complete support: MSTest, for example, rejects properties that return `bool`.

## Next

[Tutorial 6: Advanced Patterns](06-advanced-patterns.md) — source generators, settings, and the example database.
