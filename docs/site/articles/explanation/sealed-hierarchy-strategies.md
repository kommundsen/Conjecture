# Understanding sealed hierarchy strategies

Before C# 15 had unions, an abstract base class with a fixed set of subclasses was the usual way to model a choice between a few types. Conjecture's source generator recognizes this pattern and derives a `Strategy.OneOf` strategy automatically.

## The pattern

A fixed set of alternatives looks like this:

```csharp
public abstract class Shape { }
public sealed class Circle : Shape { }
public sealed class Rectangle : Shape { }
```

When generating `Shape` values for property tests you want every subtype represented, not just one. `Strategy.OneOf` is the right combinator: it picks uniformly among a set of strategies. Writing this by hand is mechanical repetition — exactly what a source generator should eliminate.

## How the generator works

When `[GenerateStrategy]` is applied to an abstract class, the generator switches to hierarchy mode:

1. It walks the entire compilation looking for concrete classes that inherit (directly or indirectly) from the base.
2. For each concrete subtype decorated with `[GenerateStrategy]`, it collects the subtype's own generated `IStrategyProvider<T>`.
3. It emits a provider for the base type that calls `Strategy.OneOf` over all the collected subtype strategies, casting each result up to the base type.

The output for `Shape` / `Circle` / `Rectangle` looks like:

```csharp
internal sealed class ShapeStrategyProvider : IStrategyProvider<Shape>
{
    public Strategy<Shape> Create() =>
        Strategy.OneOf(
            new CircleStrategyProvider().Create().Select(static x => (Shape)x),
            new RectangleStrategyProvider().Create().Select(static x => (Shape)x)
        );
}
```

Each subtype appears with equal probability. Shrinking works correctly because `Strategy.OneOf` delegates shrinking to whichever branch was chosen.

## The same-compilation constraint

The generator only sees types in the current compilation. Subtypes defined in a referenced assembly are invisible to Roslyn's incremental generator pipeline — they are not part of the syntax tree being processed.

This is intentional, not a limitation to work around. A hierarchy that spans assemblies is not a closed set from the generator's perspective: there is no way to enumerate all subtypes statically. The pattern is most useful precisely when the set of cases is closed and known at compile time.

If you control an external subtype assembly and want it included, move the subtype into the same project, or define a manual `IStrategyProvider<Base>` implementation that assembles the `OneOf` by hand.

Concrete subtypes that exist in the compilation but lack `[GenerateStrategy]` trigger a **CON205** warning so you don't silently miss a case.

## C# 15 unions

A `union` lists its cases, so the generator knows them without an attribute on each one. Conjecture supports it, see [Unions](../reference/generate-for.md#unions). Abstract base classes keep working, and suit cases that share members.

## Further reading

- [How to generate sealed class hierarchies](../how-to/use-sealed-hierarchy-strategies.md)
- [Reference: Analyzers — CON205, CON300–CON302](../reference/analyzers.md#source-generator-diagnostics)
- [How to use source generators](../how-to/use-source-generators.md) — the concrete-type path
