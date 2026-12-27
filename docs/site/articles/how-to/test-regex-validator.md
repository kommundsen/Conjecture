# How to test a regex validator with property-based tests

Use `Strategy.Matching` and `Strategy.NotMatching` to test that a validator accepts every valid text and rejects the others.

The examples test a record that checks its value with `[RegularExpression]`:

```csharp
using System.ComponentModel.DataAnnotations;

public record ProductCode([property: RegularExpression(@"^[A-Z]{3}-\d{4}$")] string Value)
{
    public bool IsValid()
    {
        return Validator.TryValidateObject(this, new ValidationContext(this), null, validateAllProperties: true);
    }
}
```

## Test valid and invalid text

`[StrategyRegex]` on a parameter gives text that matches a pattern. For text that doesn't, use `Strategy.NotMatching`:

```csharp
using Conjecture;

public class ProductCodeTests
{
    private const string Pattern = @"^[A-Z]{3}-\d{4}$";

    private static Strategy<string> WrongCodes()
    {
        return Strategy.NotMatching(Pattern).NonEmpty();
    }

    [PropertyTest]
    public void ProductCode_MatchingText_IsValid([StrategyRegex(Pattern)] string code)
    {
        Assert.True(new ProductCode(code).IsValid());
    }

    [PropertyTest]
    public void ProductCode_OtherText_IsNotValid([FromMethod(nameof(WrongCodes))] string code)
    {
        Assert.False(new ProductCode(code).IsValid());
    }
}
```

`[RegularExpression]` accepts an empty text on purpose, so the strategy leaves it out. Add `[Required]` if your code must reject it.

Write the pattern in the test again, instead of using the one from your code. Otherwise a mistake in the pattern is in the test too, and nothing fails.

## Use a pattern from your code

To test code that *uses* a pattern, pass the `Regex` itself. Its options, such as `IgnoreCase`, then apply to the generated text too:

```csharp
using System.Text.RegularExpressions;
using Conjecture;

public static partial class OrderLine
{
    [GeneratedRegex(@"^(?<count>[1-9]\d{0,3})x (?<name>\w+)$")]
    public static partial Regex Format();

    public static (int Count, string Name) Parse(string line)
    {
        var match = Format().Match(line);
        return (int.Parse(match.Groups["count"].Value), match.Groups["name"].Value);
    }
}

public class OrderLineTests
{
    private static Strategy<string> Lines()
    {
        return Strategy.Matching(OrderLine.Format());
    }

    [PropertyTest]
    public void Parse_ReadsEveryLineInTheFormat([FromMethod(nameof(Lines))] string line)
    {
        var (count, name) = OrderLine.Parse(line);

        Assert.Equal(line, $"{count}x {name}");
    }
}
```

## Use known formats

For common formats there are strategies without a pattern, such as `Strategy.GuidStrings()` and `Strategy.EmailAddressStrings()`. See [the list of known formats](../reference/regex-strategies.md#known-formats). For text that isn't in a format, use `Strategy.NotMatching(KnownRegex.Email)`.

## See also

- [Reference: Regex strategies](../reference/regex-strategies.md)
- [Explanation: How the regex strategies work](../explanation/regex-engine.md)
