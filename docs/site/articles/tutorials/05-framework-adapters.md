# Tutorial 5: Framework Adapters

Conjecture works with xUnit v3, NUnit and MSTest. The `[Property]` attribute and core API are identical across all adapters — only the package name and attribute namespace differ.

## Side-by-Side Comparison

# [xUnit v3](#tab/xunit-v3)

```csharp
using Conjecture.Xunit.V3;

public class MathTests
{
    [Property]
    public bool Addition_is_commutative(int a, int b) => a + b == b + a;

    [Property(MaxExamples = 500)]
    public void Abs_is_non_negative(int value)
    {
        Assume.That(value != int.MinValue);
        Assert.True(Math.Abs(value) >= 0);
    }
}
```

Package: `Conjecture.Xunit.V3`

# [NUnit](#tab/nunit)

```csharp
using NUnit.Framework;
using PropertyAttribute = Conjecture.NUnit.PropertyAttribute;

public class MathTests
{
    [Property]
    public bool Addition_is_commutative(int a, int b) => a + b == b + a;

    [Property(MaxExamples = 500)]
    public void Abs_is_non_negative(int value)
    {
        Assume.That(value != int.MinValue);
        Assert.That(Math.Abs(value), Is.GreaterThanOrEqualTo(0));
    }
}
```

Package: `Conjecture.NUnit`

# [MSTest](#tab/mstest)

```csharp
using Conjecture.MSTest;
using Microsoft.VisualStudio.TestTools.UnitTesting;

[TestClass]
public class MathTests
{
    [Property]
    public bool Addition_is_commutative(int a, int b) => a + b == b + a;

    [Property(MaxExamples = 500)]
    public void Abs_is_non_negative(int value)
    {
        Assume.That(value != int.MinValue);
        Assert.IsTrue(Math.Abs(value) >= 0);
    }
}
```

Package: `Conjecture.MSTest`

> **Note:** MSTest requires `[TestClass]` on the class. The other frameworks don't.

***

## Shared Features

All adapters support the same `[Property]` properties:

| Property | Type | Default | Description |
|---|---|---|---|
| `MaxExamples` | `int` | 100 | Examples to generate |
| `Seed` | `ulong` | not set (random) | Fixed seed for reproducibility |
| `Database` | `bool` | `true` | Persist failing examples |
| `MaxStrategyRejections` | `int` | 5 | Max filter rejections per strategy |
| `DeadlineMs` | `int` | 0 (none) | Per-example timeout in ms |
| `Targeting` | `bool` | `true` | Run a targeting phase after generation |
| `TargetingProportion` | `double` | 0.5 | Fraction of `MaxExamples` budget for targeting |
| `ExportReproductionOnFailure` | `bool` | `false` | Write a reproduction file on failure |
| `ReproductionOutputPath` | `string` | `.conjecture/repros/` | Output directory for reproduction files |

All adapters also support:
- `[Sample(...)]` — explicit test cases
- `[From<T>]` — custom strategy providers
- `[FromMethod("Method")]` — factory methods
- `Assume.That(condition)` — filtering
- Automatic strategy resolution from parameter types
- Byte-stream shrinking

## Choosing a Framework

The choice is usually dictated by your existing test suite. Conjecture's `[Property]` tests coexist with your regular `[Fact]`/`[Test]`/`[TestMethod]` tests in the same project.

For a new project without a test framework, choose `Conjecture.Xunit.V3`. It has the most complete support: MSTest, for example, rejects properties that return `bool`.

## Next

[Tutorial 6: Advanced Patterns](06-advanced-patterns.md) — source generators, settings, and the example database.
