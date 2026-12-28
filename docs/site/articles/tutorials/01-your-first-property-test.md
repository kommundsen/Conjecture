# Tutorial 1: Your First Property Test

This tutorial walks you through writing and running your first property-based test with Conjecture.

## Prerequisites

- .NET 10 SDK or later
- A test project with a Conjecture adapter installed (see [How to install](../how-to/install.md))

## What We're Testing

Suppose you have a `StringUtils` class:

```csharp
public static class StringUtils
{
    public static string Reverse(string input)
    {
        var chars = input.ToCharArray();
        Array.Reverse(chars);
        return new string(chars);
    }
}
```

A traditional unit test might check a few specific cases. A property test describes a rule that must hold for *all* strings.

## Writing the Property

# [xUnit v3](#tab/xunit-v3)

```csharp
using Conjecture;

public class StringUtilsTests
{
    [PropertyTest]
    public bool Reverse_twice_returns_original(string input)
    {
        return StringUtils.Reverse(StringUtils.Reverse(input)) == input;
    }
}
```

# [NUnit](#tab/nunit)

```csharp
using Conjecture;
using NUnit.Framework;

[TestFixture]
public class StringUtilsTests
{
    [PropertyTest]
    public bool Reverse_twice_returns_original(string input)
    {
        return StringUtils.Reverse(StringUtils.Reverse(input)) == input;
    }
}
```

# [MSTest](#tab/mstest)

```csharp
using Conjecture;
using Microsoft.VisualStudio.TestTools.UnitTesting;

[TestClass]
public class StringUtilsTests
{
    [PropertyTest]
    public void Reverse_twice_returns_original(string input)
    {
        Assert.AreEqual(input, StringUtils.Reverse(StringUtils.Reverse(input)));
    }
}
```

***

That's it. The `[PropertyTest]` attribute tells Conjecture to:

1. Generate 100 random `string` values
2. Pass each to your method
3. Assert the return value is `true` (MSTest only runs methods that return `void`, `Task` or `ValueTask`, so use its assertions there)
4. If any fails, shrink to the smallest counterexample

## Running It

```bash
dotnet test
```

The test passes. Test Explorer and Rider also show what it tested, and so does `dotnet test` [when you ask for it](../how-to/see-what-was-tested.md#read-the-summary):

```text
Tested 100 examples.
  input: empty 6%, 1 character 9%, 2 to 5 characters 24%, more 61%
```

## Properties That Use Assertions

Return `void` and use your framework's assertions instead of returning `bool`:

# [xUnit v3](#tab/xunit-v3)

```csharp
[PropertyTest]
public void Reverse_preserves_length(string input)
{
    Assert.Equal(input.Length, StringUtils.Reverse(input).Length);
}
```

# [NUnit](#tab/nunit)

```csharp
[PropertyTest]
public void Reverse_preserves_length(string input)
{
    Assert.That(StringUtils.Reverse(input).Length, Is.EqualTo(input.Length));
}
```

# [MSTest](#tab/mstest)

```csharp
[PropertyTest]
public void Reverse_preserves_length(string input)
{
    Assert.AreEqual(input.Length, StringUtils.Reverse(input).Length);
}
```

***

## A Failing Property

Let's write a property that exposes a bug. Suppose someone added a broken `Capitalize` method to `StringUtils`:

```csharp
public static class StringUtils
{
    // Reverse, as before

    public static string Capitalize(string input) =>
        input.Length > 0 ? char.ToUpper(input[0]) + input[1..] : input;
}
```

Test it:

```csharp
[PropertyTest]
public bool Capitalize_starts_with_uppercase(string input)
{
    var result = StringUtils.Capitalize(input);
    return result.Length == 0 || char.IsUpper(result[0]);
}
```

With MSTest, return `void` and write `Assert.IsTrue(...)`, as before.

The test fails for each text that starts with something other than a letter, such as `"1abc"`. Conjecture shrinks the text it found to a single space:

```text
input = " "
```

So either `Capitalize` or the property has to say what happens to texts that don't start with a letter.

## Filtering with `Assume`

If you want to test only non-empty strings:

```csharp
[PropertyTest]
public bool Capitalize_non_empty(string input)
{
    Property.Assume(input.Length > 0);
    return StringUtils.Capitalize(input).Length > 0;
}
```

`Property.Assume` skips the current example if the condition is false. Use it sparingly — if too many examples are filtered, Conjecture raises `ConjectureException`.

## Key Takeaways

- `[PropertyTest]` replaces `[Fact]` — Conjecture generates inputs automatically
- Return `bool` for simple assertions, `void` for framework assertions
- Shrinking is automatic — you get the smallest failing input for free
- `Property.Assume(condition)` filters unwanted inputs

## Next

[Tutorial 2: Strategies and Composition](02-strategies-and-composition.md) — learn how to control what gets generated.
