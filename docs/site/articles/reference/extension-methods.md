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

## The `|` operator

`|` combines two strategies. Each example uses one of them:

```csharp
Strategy<int> smallOrLarge = Strategy.Integers<int>(0, 10) | Strategy.Integers<int>(990, 1000);
// The same as Strategy.OneOf(Strategy.Integers<int>(0, 10), Strategy.Integers<int>(990, 1000))
```

It works for more than two:

```csharp
Strategy<string> keywords =
    Strategy.Constant("true") |
    Strategy.Constant("false") |
    Strategy.Constant("null");
```

With more than two, they aren't equally likely. In `a | b | c`, half of the values come from `c`. To pick each one equally often, use `Strategy.OneOf(a, b, c)`.
