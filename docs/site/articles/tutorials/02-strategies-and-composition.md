# Tutorial 2: Strategies and Composition

A strategy says how to generate values. In [Tutorial 1](01-your-first-property-test.md), Conjecture picked one from the type of the parameter. Here you make your own.

## Create a strategy

The methods of `Strategy` create strategies:

```csharp
using Conjecture;

// Any integer type
Strategy.Integers<int>();             // full int range
Strategy.Integers<int>(0, 100);       // [0, 100]
Strategy.Integers<byte>();            // [0, 255]
Strategy.Integers<long>(1, 1_000_000); // bounded long

// Floating point
Strategy.Doubles();                   // any double (including NaN, +/-Inf)
Strategy.Doubles(0.0, 1.0);          // [0.0, 1.0]
Strategy.Floats();

// Other primitives
Strategy.Booleans();
Strategy.Strings(minLength: 1, maxLength: 100);
Strategy.Enums<DayOfWeek>();

// Collections
Strategy.Arrays<byte>(Strategy.Integers<byte>(), minSize: 16, maxSize: 16); // fixed-size byte array
Strategy.Lists(Strategy.Integers<int>(), minSize: 1, maxSize: 50);
Strategy.Sets(Strategy.Strings());
Strategy.Dictionaries(Strategy.Strings(), Strategy.Integers<int>());

// Fixed values
Strategy.Constant(42);                    // always produces 42
Strategy.ElementOf(new[] { "red", "green", "blue" });

// Alternatives
Strategy.OneOf(strategyA, strategyB); // picks one strategy per example

// Nullability
Strategy.Integers<int>().OrNull(); // int or null

// Tuples
Strategy.Tuples(Strategy.Strings(), Strategy.Integers<int>());
```

The [reference](../reference/strategies.md) lists all of them.

## Change and combine strategies

### `Select` changes each value

```csharp
// Prices in steps of 0.05
Strategy<decimal> prices = Strategy.Integers<int>(1, 2_000).Select(n => n * 0.05m);
```

### `Where` leaves out values

```csharp
// Only odd numbers
Strategy<int> odds = Strategy.Integers<int>(0, 1000).Where(n => n % 2 != 0);
```

> [!WARNING]
> Don't leave out most of the values. The test gets slow, and Conjecture stops it when too many are rejected. Limit the range instead.

### `SelectMany` uses one value to generate the next

```csharp
// Generate a list, then pick an element from it
Strategy<(List<int> list, int element)> listWithElement =
    Strategy.Lists(Strategy.Integers<int>(), minSize: 1)
        .SelectMany(list =>
            Strategy.ElementOf(list).Select(elem => (list, elem)));
```

### `Zip` makes pairs

```csharp
Strategy<(string, int)> pairs =
    Strategy.Strings().Zip(Strategy.Integers<int>());

// With projection:
Strategy<KeyValuePair<string, int>> kvps =
    Strategy.Strings().Zip(
        Strategy.Integers<int>(),
        (k, v) => new KeyValuePair<string, int>(k, v));
```

### `OrNull` adds `null`

```csharp
Strategy<int?> maybeInt = Strategy.Integers<int>().OrNull();
```

### `WithLabel` names the value

```csharp
Strategy<int> ages = Strategy.Integers<int>(0, 150).WithLabel("age");
```

The failure message of `Property.ForAll` then says `age = 18` instead of `value = 18`. In a `[PropertyTest]`, the message uses the names of the parameters.

## Query syntax

The same works with `from` and `select`:

```csharp
var orderStrategy =
    from customerId in Strategy.Integers<int>(1, 10_000)
    from itemCount in Strategy.Integers<int>(1, 20)
    from items in Strategy.Lists(
        Strategy.Strings(minLength: 1, maxLength: 30),
        minSize: itemCount, maxSize: itemCount)
    select new Order(customerId, items);
```

## `Strategy.Compose`

When you need loops or conditions, use `Strategy.Compose`:

```csharp
var bstStrategy = Strategy.Compose<BinarySearchTree>(ctx =>
{
    var size = ctx.Generate(Strategy.Integers<int>(0, 100));
    var tree = new BinarySearchTree();
    for (int i = 0; i < size; i++)
    {
        tree.Insert(ctx.Generate(Strategy.Integers<int>()));
    }
    return tree;
});
```

- `ctx.Generate(strategy)` gives a value from a strategy.
- `ctx.Assume(condition)` skips the example if the condition is false.
- `ctx.Maximize(number)` and `ctx.Minimize(number)` steer later examples. See [How to use targeted testing](../how-to/use-targeted-testing.md).

## Use it in a test

Put the strategy in a class that implements `IStrategyProvider<T>`:

```csharp
public class OrderStrategy : IStrategyProvider<Order>
{
    public Strategy<Order> Create() =>
        from customerId in Strategy.Integers<int>(1, 10_000)
        from items in Strategy.Lists(Strategy.Strings(minLength: 1), minSize: 1)
        select new Order(customerId, items);
}

[PropertyTest]
public bool Orders_have_items([From<OrderStrategy>] Order order)
{
    return order.Items.Count > 0;
}
```

## Next

[Tutorial 3: Custom Strategies](03-custom-strategies.md) shows the other ways to use a strategy in a test.
