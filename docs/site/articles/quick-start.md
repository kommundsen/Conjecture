# Quick Start

Get a property test running in under 5 minutes. To try Conjecture without installing anything, open the [playground](../playground/index.html).

## 1. Create a Test Project

# [xUnit v3](#tab/xunit-v3)

```bash
dotnet new install xunit.v3.templates
dotnet new xunit3 -n MyProject.Tests
cd MyProject.Tests
dotnet add package Conjecture.Xunit.V3
```

The `xunit` template that comes with .NET is for xUnit v2, which Conjecture doesn't support. If your solution already has tests, see [Add Conjecture to an existing solution](how-to/add-to-existing-solution.md) first, because the template can change how `dotnet test` runs all of them.

# [NUnit](#tab/nunit)

```bash
dotnet new nunit -n MyProject.Tests
cd MyProject.Tests
dotnet add package NUnit
dotnet add package Conjecture.NUnit
```

The third line updates NUnit, because the template can have an older version than Conjecture needs.

# [MSTest](#tab/mstest)

```bash
dotnet new mstest -n MyProject.Tests
cd MyProject.Tests
dotnet add package MSTest
dotnet add package Conjecture.MSTest
```

The third line updates MSTest, because the template can have an older version than Conjecture needs.

***

## 2. Write a Property Test

Replace the default test class with:

# [xUnit v3](#tab/xunit-v3)

```csharp
using Conjecture;

namespace MyProject.Tests;

public class MathTests
{
    [PropertyTest]
    public bool Addition_is_commutative(int a, int b)
    {
        return a + b == b + a;
    }

    [PropertyTest]
    public bool Abs_is_non_negative(int value)
    {
        // Skip int.MinValue — Math.Abs throws for it
        Property.Assume(value != int.MinValue);
        return Math.Abs(value) >= 0;
    }
}
```

# [NUnit](#tab/nunit)

```csharp
using Conjecture;
using NUnit.Framework;

namespace MyProject.Tests;

[TestFixture]
public class MathTests
{
    [PropertyTest]
    public bool Addition_is_commutative(int a, int b)
    {
        return a + b == b + a;
    }

    [PropertyTest]
    public bool Abs_is_non_negative(int value)
    {
        // Skip int.MinValue — Math.Abs throws for it
        Property.Assume(value != int.MinValue);
        return Math.Abs(value) >= 0;
    }
}
```

# [MSTest](#tab/mstest)

```csharp
using Conjecture;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace MyProject.Tests;

[TestClass]
public class MathTests
{
    [PropertyTest]
    public void Addition_is_commutative(int a, int b)
    {
        Assert.AreEqual(a + b, b + a);
    }

    [PropertyTest]
    public void Abs_is_non_negative(int value)
    {
        // Skip int.MinValue — Math.Abs throws for it
        Property.Assume(value != int.MinValue);
        Assert.IsTrue(Math.Abs(value) >= 0);
    }
}
```

***

If the build fails with CA1707 because of the underscores in the names, [turn that rule off for the test project](how-to/troubleshoot.md#the-build-fails-with-ca1707).

## 3. Run

```bash
dotnet test
```

Each `[PropertyTest]` method runs 100 times with randomly generated inputs. If a property fails, you'll see the shrunk counterexample in the test output.

## 4. See Shrinking in Action

Write a property that fails:

```csharp
[PropertyTest]
public bool All_ints_are_small(int value)
{
    return value < 1000;
}
```

With MSTest, make it `void` and write `Assert.IsTrue(value < 1000);`. The same goes for the samples below that return `bool`.

Run it, and Conjecture will find a counterexample and shrink it down to `1000` — the smallest integer that violates the property.

It also saves that example in a file next to the test's source file, such as `UnitTest1.MathTests.All_ints_are_small-c5f540e3.conjecture.txt`, and tries it first on the next run. When the test passes again, the file is deleted. See [How to manage saved examples](how-to/manage-example-database.md) for whether to commit these files.

## Return Types

Property methods can return `bool` (Conjecture asserts it's `true`) or `void` (use your framework's assertions):

> [!NOTE]
> MSTest only runs test methods that return `void`, `Task` or `ValueTask`, so use assertions there.

# [xUnit v3](#tab/xunit-v3)

```csharp
[PropertyTest]
public void Sorting_preserves_length(List<int> items)
{
    var sorted = items.OrderBy(x => x).ToList();
    Assert.Equal(items.Count, sorted.Count);
}
```

# [NUnit](#tab/nunit)

```csharp
[PropertyTest]
public void Sorting_preserves_length(List<int> items)
{
    var sorted = items.OrderBy(x => x).ToList();
    Assert.That(sorted.Count, Is.EqualTo(items.Count));
}
```

# [MSTest](#tab/mstest)

```csharp
[PropertyTest]
public void Sorting_preserves_length(List<int> items)
{
    var sorted = items.OrderBy(x => x).ToList();
    Assert.AreEqual(items.Count, sorted.Count);
}
```

***

## Explicit Examples

Use `[Example]` to add specific cases that always run before generated ones:

```csharp
[PropertyTest]
[Example(0)]
[Example(int.MaxValue)]
[Example(-int.MaxValue)]
public bool Abs_doesnt_throw_for(int value)
{
    Property.Assume(value != int.MinValue);
    return Math.Abs(value) >= 0;
}
```

For records and other types that an attribute can't hold, use [`[ExamplesFromMethod]`](reference/attributes.md#examplesfrommethod).

## Your Own Types

A record or class works as a parameter too, without an attribute on it:

```csharp
public record Customer(string Name, int Age, List<string> Tags);

[PropertyTest]
public void Customer_equals_its_copy(Customer customer)
{
    Assert.Equal(customer, customer with { });
}
```

See [How to generate values of your own types](how-to/use-source-generators.md) to limit the values.

## Custom Strategies

Control how parameters are generated with `[From<T>]`:

```csharp
public class PositiveInts : IStrategyProvider<int>
{
    public Strategy<int> Create() => Strategy.Integers<int>(1, int.MaxValue);
}

[PropertyTest]
public bool Positive_ints_are_positive([From<PositiveInts>] int value)
{
    return value > 0;
}
```

## What's Next

- [Reference: Settings](reference/settings.md) — tune `MaxExamples`, deadlines, seeds
- [Tutorials](tutorials/01-your-first-property-test.md) — full tutorial series
- [Porting Guide](porting-guide.md) — coming from Python Hypothesis?
- [Versions and compatibility](reference/versions.md) — what an update can change
