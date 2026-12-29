# Quick Start

Write and run your first property test. To try Conjecture without installing anything, open the [playground](../playground/index.html).

## 1. Create a test project

# [xUnit v3](#tab/xunit-v3)

```bash
dotnet new install xunit.v3.templates
dotnet new xunit3 -n MyProject.Tests
cd MyProject.Tests
dotnet add package Conjecture.Xunit.V3
```

Don't use the `xunit` template that comes with .NET. It is for xUnit v2, which Conjecture doesn't support. If your solution already has tests, read [Add Conjecture to an existing solution](how-to/add-to-existing-solution.md) first, because the template can change how `dotnet test` runs all of them.

# [NUnit](#tab/nunit)

```bash
dotnet new nunit -n MyProject.Tests
cd MyProject.Tests
dotnet add package NUnit
dotnet add package Conjecture.NUnit
```

The third line updates NUnit, because the template may have an older version than Conjecture needs.

# [MSTest](#tab/mstest)

```bash
dotnet new mstest -n MyProject.Tests
cd MyProject.Tests
dotnet add package MSTest
dotnet add package Conjecture.MSTest
```

The third line updates MSTest, because the template may have an older version than Conjecture needs.

***

## 2. Write a property test

Replace the test class from the template with:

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
        // Skip int.MinValue, because Math.Abs throws for it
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
        // Skip int.MinValue, because Math.Abs throws for it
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
        // Skip int.MinValue, because Math.Abs throws for it
        Property.Assume(value != int.MinValue);
        Assert.IsTrue(Math.Abs(value) >= 0);
    }
}
```

***

If the build fails with CA1707 because of the underscores in the names, [turn that rule off for the test project](how-to/troubleshoot.md#the-build-fails-with-ca1707).

## 3. Run it

```bash
dotnet test
```

Each property runs 100 times with different input.

## 4. See a failure

Add a property that is wrong:

```csharp
[PropertyTest]
public bool All_ints_are_small(int value)
{
    return value < 1000;
}
```

With MSTest, make it `void` and write `Assert.IsTrue(value < 1000);`. MSTest only runs methods that return `void`, `Task` or `ValueTask`, so the same goes for all samples that return `bool`.

Conjecture finds a number that fails, and shrinks it to `1000`, the smallest one.

It also saves the example in a file next to the test, such as `UnitTest1.MathTests.All_ints_are_small-c5f540e3.conjecture.txt`, and tries it first in the next run. When the test passes, the file is deleted. See [How to manage saved examples](how-to/manage-example-database.md) for whether to commit these files.

## Use assertions

A property can return `bool`, or use the assertions of your framework:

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

## Add your own examples

`[Example]` adds a case that always runs, before the generated ones:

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

## Use your own types

A record or class works as a parameter too:

```csharp
public record Customer(string Name, int Age, List<string> Tags);

[PropertyTest]
public void Customer_equals_its_copy(Customer customer)
{
    Assert.Equal(customer, customer with { });
}
```

See [How to generate values of your own types](how-to/use-source-generators.md) to limit the values.

## Choose the values

`[From<T>]` picks a strategy, which says how to generate the values:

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

## Next

- [Tutorials](tutorials/01-your-first-property-test.md)
- [Settings](reference/settings.md), such as the number of examples
