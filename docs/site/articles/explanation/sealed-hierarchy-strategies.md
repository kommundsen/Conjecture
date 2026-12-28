# Understanding sealed hierarchy strategies

Before C# 15 had unions, an abstract base class with a fixed set of subclasses was the usual way to model a choice between a few types. Conjecture's source generator recognizes this pattern and derives a `Strategy.OneOf` strategy automatically. An interface works the same way.

## The pattern

A fixed set of alternatives looks like this:

```csharp
public abstract class Shape { }
public sealed class Circle : Shape { }
public sealed class Rectangle : Shape { }
```

When generating `Shape` values for property tests you want every subtype represented, not just one. `Strategy.OneOf` is the right combinator: it picks uniformly among a set of strategies. Writing this by hand is mechanical repetition — exactly what a source generator should eliminate.

## How the generator works

When a test uses an abstract class or an interface, the generator:

1. Looks through the project of the base type for concrete types that inherit from it, directly or not.
2. Writes a strategy for each of them, or uses the one from a provider with `[DefaultStrategy]`.
3. Writes a provider for the base type that calls `Strategy.OneOf` with all of them.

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

## Only the project of the base type

The generator doesn't look for subtypes in other projects. A hierarchy that anyone can extend is not a closed set: the test would silently get other types when a reference is added. In the project of the base type, a new subtype is almost always one that the code must handle.

To include others, write an `IStrategyProvider<Shape>` with `[DefaultStrategy]` that lists them in `Strategy.OneOf`.

With `[GenerateStrategy]` on the base type, only subtypes that have the attribute too are included. The others give a **CON205** warning, so that you don't miss a case.

## C# 15 unions

A `union` lists its cases, so the generator knows them without an attribute on each one. Conjecture supports it, see [Unions](../reference/generate-for.md#unions). Abstract base classes keep working, and suit cases that share members.

## Further reading

- [How to generate each type of a hierarchy](../how-to/use-sealed-hierarchy-strategies.md)
- [Reference: Analyzers — CON205, CON300–CON302](../reference/analyzers.md#source-generator-diagnostics)
- [How to generate values of your own types](../how-to/use-source-generators.md)
