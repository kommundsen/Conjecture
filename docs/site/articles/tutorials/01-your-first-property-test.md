# Tutorial 1: Your First Property Test

You need a test project with Conjecture. See [How to install](../how-to/install.md).

## The code to test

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

A normal test checks a few strings. A property test says what must be true for all of them.

## Write the property

Reversing a string twice should give the same string:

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

Conjecture calls the method with 100 strings. The test fails if one of the calls returns `false` or throws. MSTest doesn't run methods that return `bool`, so use an assertion there.

## Run it

```bash
dotnet test
```

The test passes. Test Explorer and Rider also show what it tested. `dotnet test` does so [when you ask for it](../how-to/see-what-was-tested.md#read-the-summary):

```text
Tested 100 examples.
  input: empty 6%, 1 character 9%, 2 to 5 characters 24%, more 61%
```

## Use assertions

You can also return `void` and use the assertions of your framework:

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

## Find a bug

Add a `Capitalize` method to `StringUtils`:

```csharp
public static class StringUtils
{
    // Reverse, as before

    public static string Capitalize(string input) =>
        input.Length > 0 ? char.ToUpper(input[0]) + input[1..] : input;
}
```

And a test:

```csharp
[PropertyTest]
public bool Capitalize_starts_with_uppercase(string input)
{
    var result = StringUtils.Capitalize(input);
    return result.Length == 0 || char.IsUpper(result[0]);
}
```

With MSTest, return `void` and write `Assert.IsTrue(...)`.

The test fails for each string that doesn't start with a letter, such as `"1abc"`. Conjecture shrinks the string to a single space:

```text
input = " "
```

So either the method or the property has to say what happens to such strings.

## Skip some input

`Property.Assume` skips an example when the condition is false:

```csharp
[PropertyTest]
public bool Capitalize_non_empty(string input)
{
    Property.Assume(input.Length > 0);
    return StringUtils.Capitalize(input).Length > 0;
}
```

Don't skip too much. If nearly all examples are skipped, the test stops with a `ConjectureException`.

## Next

[Tutorial 2: Strategies and Composition](02-strategies-and-composition.md) shows how to choose what is generated.
