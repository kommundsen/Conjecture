# How to use targeted testing

Random generation is excellent at finding bugs distributed across the input space. Targeted testing steers generation toward extremes — very long lists, deeply nested structures, values near boundaries — using your feedback to guide the search.

> [!NOTE]
> For background on how the hill-climbing phase works and when to use it, see [Understanding targeted testing](../explanation/targeted-testing.md).

## When to use targeted testing

Use `Property.Maximize` or `Property.Minimize` when:

- Bugs are **concentrated at extremes** (large inputs, edge values).
- You want to stress-test performance characteristics (e.g., find inputs that cause O(n²) behaviour).
- Pure random generation would need thousands of examples to reach the interesting region.

For properties where bugs are uniformly distributed, plain `[PropertyTest]` tests are simpler and equally effective.

## Basic usage

Call `Property.Maximize` (or `Property.Minimize`) anywhere in a `[PropertyTest]` test body:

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

Use `Property.Minimize` for a number that should get smaller, such as the room that is left before a limit:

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

The `label` parameter (default `"default"`) identifies the metric. Multiple labels are optimized independently.

## Track multiple metrics

A single property can maximize multiple independent dimensions:

```csharp
[PropertyTest]
public void Every_order_is_shipped(List<List<int>> orders)
{
    Property.Maximize(orders.Count, "orders");
    Property.Maximize(orders.Sum(order => order.Count), "items");

    Assert.Equal(orders.Count, Warehouse.Ship(orders).Count);
}
```

The labels take turns in the targeting phase, one example each.

## Use targeting inside `Strategy.Compose`

If you build strategies from `Strategy.Compose`, record observations with `ctx.Maximize` or `ctx.Minimize`:

```csharp
Strategy<List<int>> longListStrategy = Strategy.Compose(ctx =>
{
    List<int> xs = ctx.Generate(Strategy.Lists(Strategy.Integers<int>(), 0, 1000));
    ctx.Maximize(xs.Count, "size");
    return xs;
});
```

They do the same as `Property.Maximize` and `Property.Minimize`.

## Adjust targeting settings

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

Setting `TargetingProportion = 0.0` disables targeting without removing the `Property.Maximize` calls — useful for comparing baseline vs. targeted runs.

## Read the output

The output of a test that passes has the best score of each label:

```text
[Information] Tested 50 examples.
  xs: empty 8%, 1 item 14%, 2 to 5 items 20%, more 58%
[Information] Targeting started: labels=list_length
[Information] Targeting complete: labels=list_length, best=list_length:87
```

[Read the summary](see-what-was-tested.md#read-the-summary) says how to see the output of tests that pass. When the test fails, the message also has the scores, under `Target scores:`.

## Best practices

**Choose metrics that correlate with bug likelihood.** Number of unique keys in a map, depth of a parse tree, total size of nested collections — these capture structural complexity that tends to expose bugs.

**Use one label per logical dimension.** Mixing unrelated scores into one label loses information.

**Combine with seeds for debugging.** When a targeted run finds a bug, pin the seed with `[PropertyTest(Seed = ...)]` to reproduce the exact targeting path. See [How to reproduce a failure](reproduce-a-failure.md).
