# Extension methods reference

Methods on `Strategy<T>` that leave out some values without a `Where` call, and an operator that combines strategies.

They try again when a value doesn't fit, so limits are faster where you can set them: `Strategy.Integers(1, 100)`, `Strategy.Strings(minLength: 1)` or `Strategy.Lists(elements, minSize: 1)`.

## Numbers

| Method | Generates |
|---|---|
| `.Positive()` | Values above zero |
| `.Negative()` | Values below zero |
| `.NonZero()` | Any value except zero |

They work for all number types:

```csharp
Strategy<int> positive = Strategy.Integers<int>().Positive();
Strategy<double> negative = Strategy.Doubles().Negative();
Strategy<decimal> nonZero = Strategy.Decimals().NonZero();
```

## Text and collections

`.NonEmpty()` leaves out empty strings, arrays, lists, sets and dictionaries:

```csharp
Strategy<string> names = Strategy.Strings().NonEmpty();
Strategy<List<int>> numbers = Strategy.Lists(Strategy.Integers<int>()).NonEmpty();
```

## `|` operator — inline `OneOf`

The `|` operator combines two strategies into a `OneOf`, picking one at random per example:

```csharp
Strategy<int> smallOrLarge = Strategy.Integers<int>(0, 10) | Strategy.Integers<int>(990, 1000);
// Equivalent to: Strategy.OneOf(Strategy.Integers<int>(0, 10), Strategy.Integers<int>(990, 1000))
```

Chain for more alternatives:

```csharp
Strategy<string> keywords =
    Strategy.Constant("true") |
    Strategy.Constant("false") |
    Strategy.Constant("null");
```

> [!NOTE]
> The `|` operator always gives equal probability to each operand, regardless of how many alternatives are chained. This is the same semantics as `Strategy.OneOf`.
