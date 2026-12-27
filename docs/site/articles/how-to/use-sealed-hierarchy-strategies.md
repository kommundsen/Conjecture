# How to generate sealed class hierarchies

Annotate an abstract base class and each concrete subtype with `[GenerateStrategy]` to get a `Strategy.OneOf` strategy that picks uniformly among all subtypes.

## Requirements

- The abstract base must be `abstract`, `partial`, and annotated with `[GenerateStrategy]`
- Each subtype you want included must be `partial` and annotated with `[GenerateStrategy]`
- All types must be in the same compilation (external assembly subtypes are not detected)

## Steps

### 1. Mark the abstract base

```csharp
using Conjecture;

[GenerateStrategy]
public abstract partial record Shape
{
    public abstract double Area();
}
```

### 2. Mark each concrete subtype

```csharp
[GenerateStrategy]
public partial record Circle(double Radius) : Shape
{
    public override double Area() => Math.PI * Radius * Radius;
}

[GenerateStrategy]
public partial record Rectangle(double Width, double Height) : Shape
{
    public override double Area() => Width * Height;
}
```

The generator emits `ShapeStrategyProvider` that picks uniformly across all decorated subtypes:

<!-- sample: not compiled, a simplified copy of what the generator writes -->
```csharp
// Auto-generated
internal sealed class ShapeStrategyProvider : IStrategyProvider<Shape>
{
    public Strategy<Shape> Create() =>
        Strategy.OneOf(
            new CircleStrategyProvider().Create().Select(static x => (Shape)x),
            new RectangleStrategyProvider().Create().Select(static x => (Shape)x)
        );
}
```

### 3. Use it in a property test

```csharp
[PropertyTest]
public void Area_IsNotNegative(Shape shape)
{
    Assert.True(shape.Area() >= 0);
}
```

The test finds a rectangle with a negative side. If your code never gets such values, limit them with `[StrategyRange(0.0, 1000.0)]` on the parameters.

## Undecorated subtypes

If a concrete subtype exists but is not annotated with `[GenerateStrategy]`, Conjecture emits a **CON205** warning at the subtype declaration site:

```csharp
[GenerateStrategy]
public abstract partial record Shape;

[GenerateStrategy]
public partial record Circle(double Radius) : Shape;

public partial record Triangle : Shape;  // CON205: excluded from ShapeStrategyProvider
```

`Triangle` will not appear in the generated `OneOf`. Add `[GenerateStrategy]` to include it, or suppress CON205 if exclusion is intentional.

## See also

- [Understanding sealed hierarchy strategies](../explanation/sealed-hierarchy-strategies.md) — design rationale and scope constraints
- [Reference: Analyzers](../reference/analyzers.md) — CON205, CON300–CON302 diagnostic details
- [How to use source generators](use-source-generators.md) — generating strategies for concrete types
