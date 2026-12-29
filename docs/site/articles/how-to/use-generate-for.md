# How to use Strategy.For&lt;T&gt;()

Use `Strategy.For<T>()` to get the strategy of a type, to change it or to combine it with others. For your own types, a source generator writes it while the test project builds, see [How to generate values of your own types](use-source-generators.md).

## Generate values for a record or class

### 1. Use a type of your production code

The type needs no attribute:

```csharp
public record Order(Guid Id, string Customer, decimal Total, DateOnly PlacedOn);
```

### 2. Use it in a property test

An `Order` parameter uses the generated strategy on its own:

```csharp
[PropertyTest]
public void Total_IsNeverNegativeAfterADiscount(Order order)
{
    Assert.True(Discounts.Apply(order).Total >= 0);
}
```

Use `Strategy.For<Order>()` to combine it with other strategies, such as a list of orders for one customer:

```csharp
Strategy<List<Order>> orders =
    from customer in Strategy.Strings(minLength: 1)
    from list in Strategy.Lists(Strategy.For<Order>(cfg => cfg.Override(o => o.Customer, Strategy.Constant(customer))))
    select list;
```

## Override specific properties at the call site

Use `Strategy.For<T>(cfg => cfg.Override(...))` to substitute a different strategy for one or more properties without creating a new provider class. To use such limits in all tests, put them in a class with [`[DefaultStrategy]`](use-source-generators.md#for-all-tests).

```csharp
Strategy<Order> highValueOrders = Strategy.For<Order>(cfg => cfg
    .Override(o => o.Total, Strategy.Decimals(1_000m, 100_000m))
    .Override(o => o.PlacedOn, Strategy.DateOnlys(
        new DateOnly(2020, 1, 1),
        new DateOnly(2026, 12, 31))));
```

Overrides compose: the rest of the properties (`Id`, `Customer`) continue to use their generated defaults.

An override that can't have an effect stops the test with a `ConjectureException`, for example for a property that is calculated from others.

## Limits as attributes

For a type in the test project, the limits can be attributes on the type itself. It then needs `[GenerateStrategy]`, and must be `partial`. Don't do this in production code, because it would depend on Conjecture.

### Constrain a numeric range

```csharp
[GenerateStrategy]
public partial record Product(
    string Name,
    [StrategyRange(0.01, 9_999.99)] decimal Price,
    [StrategyRange(0, 10_000)] int Stock);
```

`[StrategyRange]` applies to numbers, dates and times. Write a date or time as text: `[StrategyRange("2026-01-01", "2026-12-31")] DateOnly Released`.

### Constrain string length

```csharp
[GenerateStrategy]
public partial record Customer(
    [StrategyStringLength(1, 100)] string Name,
    [StrategyStringLength(5, 254)] string Email);
```

### Constrain string format with a regex

```csharp
[GenerateStrategy]
public partial record UkPostcode(
    [StrategyRegex(@"^[A-Z]{1,2}\d[A-Z\d]? \d[ABD-HJLNP-UW-Z]{2}$")] string Value);
```

## Handle self-referential types

A type that contains itself is at most 5 levels deep. A nullable part is then `null`, and a collection is empty. A type that always contains another one of itself is a build error, because its values would never end.

For another depth, write a provider with [`Strategy.Recursive`](generate-recursive-structures.md). A type with `[GenerateStrategy]` can have `[StrategyMaxDepth]` instead:

```csharp
[GenerateStrategy]
[StrategyMaxDepth(3)]
public partial class TreeNode
{
    public TreeNode(int Value, TreeNode? Left, TreeNode? Right) { /* ... */ }
    public int Value { get; }
    public TreeNode? Left { get; }
    public TreeNode? Right { get; }
}
```

Types with `[GenerateStrategy]` that contain each other need `[StrategyMaxDepth]` on at least one of them. Without it, the generator gives a **CON313** warning.

> [!TIP]
> Deeper trees find more edge cases but slow down generation and shrinking. Start with `[StrategyMaxDepth(3)]` and increase only if you need deeper coverage.

## See also

- [Reference: Strategy.For&lt;T&gt;()](../reference/generate-for.md) — attribute table, primitive mapping, diagnostics
- [Understanding Strategy.For&lt;T&gt;() source generation](../explanation/generate-for-source-generator.md) — why source generation and how the registry works
- [How to generate values of your own types](use-source-generators.md) — which types work, and limits for all tests
- [How to generate each type of a hierarchy](use-sealed-hierarchy-strategies.md) — abstract base + subtypes pattern
