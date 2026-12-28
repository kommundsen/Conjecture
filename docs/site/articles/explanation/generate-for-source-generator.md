# Understanding Strategy.For&lt;T&gt;() source generation

`Strategy.For<T>()` is the call-site entry point for a strategy the compiler derived from your type at build time. This page explains why source generation was chosen over alternatives, how the emitted code is wired together, and how `Strategy.For<T>()` fits into a broader property test.

## Why not reflection?

The obvious alternative to source generation is runtime reflection: inspect the type's constructor at runtime, resolve a strategy for each parameter type, and assemble a `Strategy.Compose` call dynamically.

Reflection works — but it has three costs that source generation avoids:

**AOT and trim compatibility.** .NET 8+ AOT compilation and IL trimming eliminate types and members that are not statically referenced. A reflection-based generator would force you to annotate every DTO with `[DynamicallyAccessedMembers]` or disable trimming for the assembly. Source generation produces ordinary C# code that the trimmer understands natively.

**Compile-time feedback.** When reflection fails — because the constructor is private, a parameter type has no strategy, or the type is abstract — the error surfaces at runtime, often in a test run. Source generation surfaces the same error as a Roslyn diagnostic at build time, before a test ever runs. The message names the part that is the reason, such as a property whose type has no public constructor.

**Debuggability.** The generated code is ordinary C# you can step through. There are no `MethodInfo.Invoke` frames, no dynamic proxy layers, no `Expression.Lambda.Compile` pipelines.

## How the generator works

The generator runs in the test project, so production code doesn't have to know Conjecture. It works in three steps:

**1. Finding the types.** It starts from the types that the tests use: the parameters of `[PropertyTest]` methods, the calls of `Strategy.For<T>()`, and the types in `[assembly: GenerateStrategy<T>]`. From there it follows the constructor parameters and the settable properties to the types inside. They can come from any referenced project, because the compiler knows the members of those too.

**2. Code emission.** For each type it writes an `IStrategyProvider<T>` that calls `Strategy.Compose`, and a variant that accepts a `ForConfiguration<T>` with overrides.

A typical emission for `Order(Guid Id, string Customer, decimal Total)` looks like:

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

**3. Registry wiring.** It also emits a `[ModuleInitializer]` that registers both the provider and the override factory with `StrategyRegistry`:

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

`[ModuleInitializer]` runs before any user code in the assembly — registration is guaranteed to be complete before the first `Strategy.For<Order>()` call.

## Why the attribute isn't on the type

Production code should not depend on its tests. An attribute on the type means a reference to a test library, and limits such as `[StrategyRange]` say how to test the type, not what it is. So the test project decides: it names the types by using them, and holds the limits in classes with `[DefaultStrategy]`.

`[GenerateStrategy]` on a type still exists, for types that belong to the tests and to explore. A `partial` type with it gets a provider with a name, such as `OrderStrategyProvider`, in its own project.

## How `Strategy.For<T>()` resolves a strategy

`Strategy.For<T>()` first looks for a provider with `[DefaultStrategy]`, and then for the one from the generator. Both are looked up by `typeof(T)` in a `ConcurrentDictionary`. Inside `Create` of a default provider, `Strategy.For<T>()` skips that provider, so that it can start from the generated strategy.

`Strategy.For<T>(cfg => ...)` takes the override path: it constructs a `ForConfiguration<T>`, runs your callback, then calls `StrategyRegistry.ResolveWithOverrides<T>(cfg)`, which invokes the override-aware factory. The override factory calls `cfg.TryGet<TProp>(propertyName)` for each parameter — if an override exists it uses it, otherwise it falls back to the default strategy.

The result is a `Strategy<T>` like any other. It composes, shrinks, and replays exactly as if you had written the `Strategy.Compose` call by hand.

## Composing with property tests

`Strategy.For<T>()` returns a `Strategy<T>`. You can use it anywhere a strategy is accepted:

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

A `[PropertyTest]` parameter of type `Order` uses the same strategy on its own.

## The registry and AOT

`StrategyRegistry` is public only because generated code in your assembly has to call it. It has its own namespace, `Conjecture.Generated`, so it doesn't show up next to the types you use. Its dictionaries use `Type` as the key rather than a generic type parameter, which is AOT-safe: no `MakeGenericType`, no `MethodInfo.Invoke`, no `Activator.CreateInstance`.

The generated factories are `static` lambdas (`static () => new OrderStrategyProvider()`). `static` lambdas are compiler-lowered to static methods, so they produce no closures and hold no references that would confuse the trimmer.

## Further reading

- [How to use Strategy.For&lt;T&gt;()](../how-to/use-generate-for.md) — step-by-step recipes
- [Reference: Strategy.For&lt;T&gt;()](../reference/generate-for.md) — attribute table, primitive mapping, diagnostics
- [How to generate values of your own types](../how-to/use-source-generators.md)
- [Understanding sealed hierarchy strategies](sealed-hierarchy-strategies.md) — hierarchy mode for abstract types
