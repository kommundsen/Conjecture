# How to use Strategy.For&lt;T&gt;()

`Strategy.For<T>()` gives you the strategy of a type, to change it or combine it with others. For your own types, [a source generator writes it](use-source-generators.md).

## Combine it with other strategies

The type needs no attribute:

```csharp
public record Order(Guid Id, string Customer, decimal Total, DateOnly PlacedOn);
```

If you only need one `Order`, use a parameter:

```csharp
[PropertyTest]
public void Total_IsNeverNegativeAfterADiscount(Order order)
{
    Assert.True(Discounts.Apply(order).Total >= 0);
}
```

For a list of orders of one customer, use `Strategy.For<Order>()`:

```csharp
Strategy<List<Order>> orders =
    from customer in Strategy.Strings(minLength: 1)
    from list in Strategy.Lists(Strategy.For<Order>(cfg => cfg.Override(o => o.Customer, Strategy.Constant(customer))))
    select list;
```

## Override properties

```csharp
Strategy<Order> highValueOrders = Strategy.For<Order>(cfg => cfg
    .Override(o => o.Total, Strategy.Decimals(1_000m, 100_000m))
    .Override(o => o.PlacedOn, Strategy.DateOnlys(
        new DateOnly(2020, 1, 1),
        new DateOnly(2026, 12, 31))));
```

The other properties keep their default strategy.

An override that does nothing stops the test with a `ConjectureException`, for example for a calculated property. To use the same limits in all tests, put them in a class with [`[DefaultStrategy]`](use-source-generators.md#for-all-tests).

## Limits as attributes

A type in the test project can have its limits as attributes. It then needs `[GenerateStrategy]` and must be `partial`. Don't do this in production code, because it would depend on Conjecture.

Numbers, dates and times:

```csharp
[GenerateStrategy]
public partial record Product(
    string Name,
    [StrategyRange(0.01, 9_999.99)] decimal Price,
    [StrategyRange(0, 10_000)] int Stock);
```

Write a date or time as text: `[StrategyRange("2026-01-01", "2026-12-31")] DateOnly Released`.

The length of a string:

```csharp
[GenerateStrategy]
public partial record Customer(
    [StrategyStringLength(1, 100)] string Name,
    [StrategyStringLength(5, 254)] string Email);
```

The format of a string:

```csharp
[GenerateStrategy]
public partial record UkPostcode(
    [StrategyRegex(@"^[A-Z]{1,2}\d[A-Z\d]? \d[ABD-HJLNP-UW-Z]{2}$")] string Value);
```

## Types that contain themselves

A type that contains itself is at most 5 levels deep. On the last level, that part is `null` or an empty collection. A type that always contains another one of itself is a build error, because its values would never end.

For another depth, write a provider with [`Strategy.Recursive`](generate-recursive-structures.md). With `[GenerateStrategy]`, use `[StrategyMaxDepth]`:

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

Types with `[GenerateStrategy]` that contain each other need `[StrategyMaxDepth]` on at least one of them. Otherwise you get a CON313 warning. Deep values take longer to generate and shrink, so start with 3.

## See also

- [How to generate values of your own types](use-source-generators.md)
- [How to generate each type of a hierarchy](use-sealed-hierarchy-strategies.md)
- [Reference: Strategy.For&lt;T&gt;()](../reference/generate-for.md)
- [Understanding Strategy.For&lt;T&gt;() source generation](../explanation/generate-for-source-generator.md)
