# Tutorial 5: Framework Adapters

Conjecture works the same way with xUnit v3, NUnit and MSTest:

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

MSTest needs `[TestClass]` on the class, and doesn't run properties that return `bool`.

***

You can have `[PropertyTest]` methods and normal tests in the same class. [Settings](../reference/settings.md) lists what you can set on `[PropertyTest]`.

If you don't have a test framework yet, use xUnit v3.

## Setup, cleanup and skipping

| | xUnit v3 | NUnit | MSTest |
|---|---|---|---|
| Instance of the test class | A new one for each example | One for all tests in the class | A new one for each example |
| Setup and cleanup, for each example | Constructor, `IAsyncLifetime`, `IDisposable` | `[SetUp]`, `[TearDown]` | `[TestInitialize]`, `[TestCleanup]` |
| Setup and cleanup, once for the class | `IClassFixture<T>` | `[OneTimeSetUp]`, `[OneTimeTearDown]` | `[ClassInitialize]`, `[ClassCleanup]` |
| Skip the whole test | `Assert.Skip` | `Assert.Ignore` | `Assert.Inconclusive` |

Setup runs for each example. A property has 100 examples, and more when it shrinks a failure. A setup of 50 milliseconds then adds about 5 seconds, so put slow setup, such as starting a server, in the setup for the class. With xUnit v3 and NUnit, the test output says so when setup and cleanup take more than a second, and more than half of the test's time.

- The deadline of an example includes its setup and cleanup.
- NUnit uses one instance of the class for all examples. Reset its fields in `[SetUp]`, or add `[FixtureLifeCycle(LifeCycle.InstancePerTestCase)]`.
- When the cleanup fails, the example fails.
- When the setup fails with xUnit v3 or NUnit, the whole test fails without an example. MSTest reports a failing example.
- To skip only the current example, use `Property.Assume`. In NUnit, `Assume.That` does the same.

## Next

[Tutorial 6: Advanced Patterns](06-advanced-patterns.md)
