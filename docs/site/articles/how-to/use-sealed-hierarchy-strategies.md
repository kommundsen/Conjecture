# How to generate each type of a hierarchy

A test with a parameter of an abstract class or an interface gets values of each type that implements it.

## Use the base type in a test

```csharp
// In your production code:
public abstract record Shape
{
    public abstract double Area();
}

public record Circle(double Radius) : Shape
{
    public override double Area() => Math.PI * Radius * Radius;
}

public record Rectangle(double Width, double Height) : Shape
{
    public override double Area() => Width * Height;
}
```

```csharp
// In your test project:
public class ShapeTests
{
    [PropertyTest]
    public void Area_IsNotNegative(Shape shape)
    {
        Assert.True(shape.Area() >= 0);
    }
}
```

A new type that inherits from `Shape` is in the test from the next build on.

This test finds a rectangle with a negative side. If your code never gets such values, limit them in the test project:

```csharp
[DefaultStrategy]
public class Rectangles : IStrategyProvider<Rectangle>
{
    public Strategy<Rectangle> Create()
    {
        Strategy<double> sides = Strategy.Doubles(0, 1_000);

        return Strategy.For<Rectangle>(c => c.Override(x => x.Width, sides).Override(x => x.Height, sides));
    }
}
```

The rectangles among the shapes then come from this class too.

## Leave out a type, or add one

The generator looks for the types in the project of the base type, and takes those that the test project can see. To choose them yourself, write a provider for the base type:

```csharp
[DefaultStrategy]
public class Shapes : IStrategyProvider<Shape>
{
    public Strategy<Shape> Create() => Strategy.OneOf(
        Strategy.For<Circle>().Select(circle => (Shape)circle),
        Strategy.For<Rectangle>().Select(rectangle => (Shape)rectangle));
}
```

## With `[GenerateStrategy]`

A hierarchy in the test project can have `[GenerateStrategy]` on the base type and on each type to include. All of them must be `partial`. A type without the attribute isn't generated, and gives a **CON205** warning:

```csharp
[GenerateStrategy]
public abstract partial record Animal;

[GenerateStrategy]
public partial record Dog(string Name) : Animal;

public partial record Cat : Animal;  // CON205: not in the strategy for Animal
```

## See also

- [Understanding sealed hierarchy strategies](../explanation/sealed-hierarchy-strategies.md): why it works this way
- [Reference: Analyzers](../reference/analyzers.md#source-generator-diagnostics): CON205, CON300 to CON302, CON310 and CON311
- [How to generate values of your own types](use-source-generators.md)
