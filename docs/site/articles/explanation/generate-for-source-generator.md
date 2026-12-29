# Understanding Strategy.For&lt;T&gt;() source generation

For your own types, `Strategy.For<T>()` returns a strategy that a source generator wrote when your test project was built. A `[PropertyTest]` parameter of type `T` uses the same strategy.

## Why not reflection?

- Errors come earlier. When a type can't be generated, the build fails and says why. With reflection, you'd find out when the test runs.
- It works with trimming and Native AOT. They remove code that is only used through reflection.
- You can step through it. The generated code is normal C#.

## How the generator works

The generator runs in the test project, so production code doesn't have to know Conjecture.

1. It finds the types that the tests use: parameters of `[PropertyTest]` methods, calls of `Strategy.For<T>()`, and `[assembly: GenerateStrategy<T>]`. From there it follows constructor parameters and settable properties to the types inside, also in other projects.
2. For each type, it writes a class with the strategy, and a variant that takes overrides.
3. It registers them in a `[ModuleInitializer]`.

For `Order(Guid Id, string Customer, decimal Total)`, the class looks like this:

<!-- sample: not compiled, a simplified copy of what the generator writes -->
```csharp
// Auto-generated
internal sealed class OrderStrategyProvider : IStrategyProvider<Order>
{
    public Strategy<Order> Create() =>
        Strategy.Compose<Order>(ctx => new Order(
            ctx.Generate(Strategy.Guids()),
            ctx.Generate(Strategy.Strings()),
            ctx.Generate(Strategy.Decimals())));

    public static Strategy<Order> CreateWithOverrides(ForConfiguration<Order> cfg) =>
        Strategy.Compose<Order>(ctx => new Order(
            ctx.Generate(cfg.TryGet<Guid>("Id") ?? Strategy.Guids()),
            ctx.Generate(cfg.TryGet<string>("Customer") ?? Strategy.Strings()),
            ctx.Generate(cfg.TryGet<decimal>("Total") ?? Strategy.Decimals())));
}
```

And the registration:

<!-- sample: not compiled, a simplified copy of what the generator writes -->
```csharp
[ModuleInitializer]
internal static void RegisterOrderStrategyProvider()
{
    StrategyRegistry.Register(typeof(Order), static () => new OrderStrategyProvider());
    StrategyRegistry.RegisterOverride(typeof(Order),
        static cfg => OrderStrategyProvider.CreateWithOverrides((ForConfiguration<Order>)cfg));
}
```

`StrategyRegistry` is only public because the generated code has to call it. Don't use it yourself.

## Which strategy you get

`Strategy.For<T>()` uses the provider with `[DefaultStrategy]` if there is one, and otherwise the generated strategy. Inside `Create` of that provider, `Strategy.For<T>()` skips the provider and gives the generated strategy, so you can start from it.

`Strategy.For<T>(cfg => ...)` uses your overrides for the properties that you name, and the default strategy for the others.

The result works like any other strategy:

```csharp
// As a standalone strategy
Strategy<Order> orders = Strategy.For<Order>();

// Composed with other strategies
Strategy<(Order, Payment)> pairs = Strategy.Tuples(
    Strategy.For<Order>(),
    Strategy.For<Payment>());

// As a stateful testing source
Strategy<StateMachineRun<ShopState>> runs =
    Strategy.StateMachineRuns(new ShopMachine());
```

## Why the attribute isn't on the type

Production code shouldn't depend on its tests. An attribute on the type needs a reference to a test library, and a limit such as `[StrategyRange]` says how to test the type, not what it is. So the limits are in classes with `[DefaultStrategy]` in the test project.

You can still put `[GenerateStrategy]` on a type that belongs to the tests. It then gets a provider with a name, such as `OrderStrategyProvider`.

## See also

- [How to use Strategy.For&lt;T&gt;()](../how-to/use-generate-for.md)
- [How to generate values of your own types](../how-to/use-source-generators.md)
- [Reference: Strategy.For&lt;T&gt;()](../reference/generate-for.md)
- [Understanding sealed hierarchy strategies](sealed-hierarchy-strategies.md)
