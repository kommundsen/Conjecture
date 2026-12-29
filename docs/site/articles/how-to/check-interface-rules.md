# How to check Equals, CompareTo and Parse

`Property.ForAllInterfaceRules` checks that a type follows the rules of the .NET interfaces that it implements. The compiler only checks that the methods exist. It can't check that equal values have equal hash codes, or that `TryParse` never throws. When a type breaks such a rule, a dictionary loses its keys, or a sorted list has the wrong order.

Use it for types with a handwritten `Equals`, `CompareTo` or `Parse`. The compiler writes `Equals` and `GetHashCode` for a record, so a record without its own versions has little to check.

## Write the test

Say that you have a product code in which the case of letters doesn't matter:

```csharp
public sealed class ProductCode(string text) : IEquatable<ProductCode>
{
    public string Text { get; } = text;

    public bool Equals(ProductCode? other)
    {
        return other is not null && Text.Equals(other.Text, StringComparison.OrdinalIgnoreCase);
    }

    public override bool Equals(object? obj) => Equals(obj as ProductCode);

    public override int GetHashCode() => Text.GetHashCode();

    public override string ToString() => Text;
}
```

Pass a strategy for one value:

```csharp
public class ProductCodeTests
{
    [Fact]
    public async Task ProductCode_FollowsTheRules()
    {
        await Property.ForAllInterfaceRules(Strategy.Strings().Select(text => new ProductCode(text)));
    }
}
```

The test fails, because `GetHashCode` doesn't ignore the case:

```text
Falsifying example found after 2 examples (shrunk 6 times)
a = A
b = a
Reproduce with: new ConjectureSettings { Seed = 0x1 }
Broken rule: equal values have equal hash codes
  a.Equals(b)      true
  a.GetHashCode()  213230973
  b.GetHashCode()  222550118
If that is on purpose, leave the rule out with except: InterfaceRules.HashCodes
```

`StringComparer.OrdinalIgnoreCase.GetHashCode(Text)` fixes it.

Conjecture makes the other values from the first one. Some are equal to it, some differ in one place or in the case of letters, and some are new. So your strategy doesn't have to make equal values.

The message shows values with `ToString`. A class without one only shows its name.

## What is checked

Conjecture finds out what the type implements, and checks the rules for that:

| The type has | Rules |
|---|---|
| `IEquatable<T>`, or its own `Equals(object)` | `Equality`, `HashCodes` |
| `==` and `!=` | `EqualityOperators` |
| `IComparable<T>` | `Order`, `OrderMatchesEquality` |
| `<`, `>`, `<=` and `>=` | `OrderOperators` |
| `IParsable<T>` or `ISpanParsable<T>` | `Parsing`, `TextRoundTrip` |
| `IUtf8SpanParsable<T>` | `Parsing` |
| `ISpanFormattable` or `IUtf8SpanFormattable` | `Formatting` |

A type with nothing of this throws an `ArgumentException`, so that the test doesn't pass without checking anything.

## Leave out a rule

Some types break a rule on purpose. An order that sorts only by priority says that two different jobs are in the same place:

```csharp
public sealed record Job(string Name, int Priority) : IComparable<Job>
{
    public int CompareTo(Job? other) => other is null ? 1 : Priority.CompareTo(other.Priority);
}

public class JobTests
{
    [Fact]
    public async Task Job_FollowsTheRules()
    {
        await Property.ForAllInterfaceRules(
            from name in Strategy.Strings()
            from priority in Strategy.Integers(1, 5)
            select new Job(name, priority),
            except: InterfaceRules.OrderMatchesEquality);
    }
}
```

Use `|` for several rules. Check first that nobody depends on the rule: a `SortedSet<Job>` keeps only one job of each priority.

## Values that can't be compared

`CompareTo` must not throw for two values of the type. If yours does so on purpose, such as for amounts in different currencies, use a strategy that makes only values that can be compared:

```csharp
public readonly record struct Money(decimal Amount, string Currency) : IComparable<Money>
{
    public int CompareTo(Money other)
    {
        return Currency == other.Currency
            ? Amount.CompareTo(other.Amount)
            : throw new InvalidOperationException("The currencies differ.");
    }
}

public class MoneyTests
{
    [Fact]
    public async Task Money_FollowsTheRules()
    {
        await Property.ForAllInterfaceRules(Strategy.Decimals(0m, 1000m).Select(amount => new Money(amount, "EUR")));
    }
}
```

## Values that can't be made

A strategy can make a value that the constructor refuses, such as an empty product code. The test then fails with `No value could be made, because the strategy threw an exception`. That is no broken rule. Limit the strategy to what the type accepts, such as `Strategy.Strings(1, 20)`.

## Include the default of a struct

Everyone can write `default(OrderId)`, even if the constructor doesn't allow such a value. A string in it is then `null`, and `Equals` or `GetHashCode` may throw. Your strategy doesn't make this value unless you add it:

```csharp
await Property.ForAllInterfaceRules(Strategy.OneOf(Strategy.For<OrderId>(), Strategy.Constant(default(OrderId))));
```

## Know the limits

- **Values with NaN aren't compared.** NaN isn't equal to itself with `==`, but it is with `Equals`, also in .NET.
- **Text is written and read with the invariant culture.**
- **The text must be the same after parsing, not the value.** `DateTime` leaves out fractions of a second, for example.
- **The [assembly settings](../reference/settings.md) come from the project of the type**, not from the test project. Pass `settings` to change something.
- **Trimming and Native AOT** can remove the methods that this looks for, so run such tests without them.

## See also

- [How to test JSON round trips](test-json-round-trips.md)
- [How to test parsers for `Span<byte>`](test-span-parsers.md)
- [Reference: Test with a strategy](../reference/strategies.md#test-with-a-strategy)
