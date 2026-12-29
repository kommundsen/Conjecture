# How to use targeted testing

Some bugs need input that is rarely generated, such as a very long list. Give Conjecture a number, and it looks for input that makes it larger or smaller. See [Understanding targeted testing](../explanation/targeted-testing.md) for how it works and when it helps.

## Look for a larger number

Call `Property.Maximize` in the test:

```csharp
[PropertyTest]
public bool Sorting_preserves_length(List<int> xs)
{
    List<int> sorted = xs.OrderBy(x => x).ToList();

    // Tell the engine to seek longer lists
    Property.Maximize(xs.Count, "list_length");

    return xs.Count == sorted.Count;
}
```

The text is a label for the number.

## Look for a smaller number

Use `Property.Minimize`, such as for the room that is left before a limit:

```csharp
[PropertyTest]
public void Reserving_never_takes_more_than_the_stock(List<int> amounts)
{
    Stock stock = new(100);
    foreach (int amount in amounts)
    {
        stock.TryReserve(amount);
    }

    Property.Minimize(stock.Left, "left");

    Assert.True(stock.Left >= 0);
}
```

## Use several numbers

Give each one a label. They take turns:

```csharp
[PropertyTest]
public void Every_order_is_shipped(List<List<int>> orders)
{
    Property.Maximize(orders.Count, "orders");
    Property.Maximize(orders.Sum(order => order.Count), "items");

    Assert.Equal(orders.Count, Warehouse.Ship(orders).Count);
}
```

## In a strategy

Inside `Strategy.Compose`, use `ctx.Maximize` or `ctx.Minimize`:

```csharp
Strategy<List<int>> longListStrategy = Strategy.Compose(ctx =>
{
    List<int> xs = ctx.Generate(Strategy.Lists(Strategy.Integers<int>(), 0, 1000));
    ctx.Maximize(xs.Count, "size");
    return xs;
});
```

## Change how much is targeted

| Setting | Default | Meaning |
|---|---|---|
| `UseTargeting` | `true` | Enable or disable the targeting phase entirely |
| `TargetingProportion` | `0.5` | Fraction of `MaxExamples` reserved for targeting. Must be in `[0.0, 1.0)` |

```csharp
[PropertyTest(TargetingProportion = 0.7)]
public void Heavy_targeting(List<int> xs)
{
    Property.Maximize(xs.Count);
    // 70% of MaxExamples spent on hill climbing
}
```

With `0.0`, the calls do nothing, so you can compare a run with targeting and one without.

## Read the output

The [output of a test that passes](see-what-was-tested.md#read-the-summary) has the best number for each label:

```text
[Information] Tested 50 examples.
  xs: empty 8%, 1 item 14%, 2 to 5 items 20%, more 58%
[Information] Targeting started: labels=list_length
[Information] Targeting complete: labels=list_length, best=list_length:87
```

When the test fails, the message has them under `Target scores:`.
