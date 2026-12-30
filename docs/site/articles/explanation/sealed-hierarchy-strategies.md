# Understanding sealed hierarchy strategies

An abstract class with a few subclasses is a common way to model a choice:

```csharp
public abstract class Shape { }
public sealed class Circle : Shape { }
public sealed class Rectangle : Shape { }
```

A test with a `Shape` parameter should get circles and rectangles. The source generator writes that strategy for you. It works for interfaces too.

## How the generator works

The generator looks in the project of the base type for all types that inherit from it or implement it, directly or not. It leaves out abstract ones. Then it combines their strategies:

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

Each type is as likely as the others. A type with a `[DefaultStrategy]` provider uses that one.

## Only the project of the base type

Types in other projects are left out. Otherwise a test could get other types only because you added a reference. To include them, write an `IStrategyProvider<Shape>` with `[DefaultStrategy]` that lists all types in `Strategy.OneOf`.

If the base type has `[GenerateStrategy]`, only the types that have it too are included. The others give a CON205 warning.

## C# 15 unions and closed classes

A `union` lists its cases, so it works too. See [Unions](../reference/generate-for.md#unions).

A `closed` class is abstract, so it works like the classes above. See [Closed hierarchies](../reference/generate-for.md#closed-hierarchies).

## See also

- [How to generate each type of a hierarchy](../how-to/use-sealed-hierarchy-strategies.md)
- [Reference: Analyzers](../reference/analyzers.md#source-generator-diagnostics)
