# How to generate values of your own types

A test can take a parameter of your own type, such as a record. A source generator in `Conjecture.Core` writes the strategy for it while your test project builds. The type itself needs no attribute, and the project that it is in needs no reference to Conjecture.

## Use the type in a test

The types can be in any project that the test project can see:

```csharp
// In your production code:
public record Address(string Street, string City, string? Region);

public record Customer(string Name, Address ShippingAddress, List<string> Tags);
```

```csharp
// In your test project:
public class CustomerTests
{
    [PropertyTest]
    public void Customer_SurvivesARoundTrip(Customer customer)
    {
        string json = JsonSerializer.Serialize(customer);

        Assert.Equal(json, JsonSerializer.Serialize(JsonSerializer.Deserialize<Customer>(json)));
    }
}
```

A type with a `double` or `float` needs [a limit](test-json-round-trips.md#limit-numbers-that-json-doesnt-have) for this test, because JSON has no infinite numbers.

The generator finds `Customer` in the test, and `Address` in `Customer`. `Strategy.For<Customer>()` gives the same strategy, to combine it with others.

This works for:

- Records, classes and structs, also generic ones. The generator calls the public constructor with the most parameters, and then sets the other public properties that have a `set` or `init`
- Abstract classes and interfaces. The test gets [each type that implements them](use-sealed-hierarchy-strategies.md)
- Types that contain themselves, such as a tree. They are at most 5 levels deep
- All [supported types](../reference/generate-for.md#supported-types) as parameters and properties

A nullable reference, such as `string? Region`, is `null` in about 10% of the values. `[Range]` from `System.ComponentModel.DataAnnotations` limits a number.

When a type can't be generated, the build says [why](../reference/generate-for.md#strategyfort-call-site-diagnostics).

## Limit the values

Many types refuse some values, or never get them in practice. When a constructor throws, the failure shows what it was called with:

```text
percent = <new Percent(value: 101) throws the exception below. ...>
```

If the constructor is right to throw, tell Conjecture which values are allowed.

### For all tests

Write an `IStrategyProvider<T>` with `[DefaultStrategy]` in the test project:

```csharp
// In your production code:
public record Line(string Product, int Quantity, decimal Price);

public record Order(Guid Id, List<Line> Lines);
```

```csharp
// In your test project:
[DefaultStrategy]
public class Lines : IStrategyProvider<Line>
{
    public Strategy<Line> Create() => Strategy.For<Line>(line => line
        .Override(x => x.Quantity, Strategy.Integers(1, 100))
        .Override(x => x.Price, Strategy.Decimals(0.01m, 9_999m)));
}
```

Every `Line` in the test project now comes from this class, also the ones in an `Order`. Inside `Create`, `Strategy.For<Line>` gives the strategy from the generator, so you only write what is different.

Several test projects can share such a class from a library. A `[DefaultStrategy]` in the test project itself wins over one from a library. It is for your own types, not for built-in ones such as `int`.

### For one test

Use `[FromMethod]`, or `[From<T>]` with a provider:

```csharp
public class OrderTests
{
    [PropertyTest]
    public void EmptyOrder_CostsNothing([FromMethod(nameof(EmptyOrders))] Order order)
    {
        Assert.Equal(0, order.Lines.Sum(line => line.Quantity * line.Price));
    }

    private static Strategy<Order> EmptyOrders() =>
        Strategy.For<Order>(order => order.Override(x => x.Lines, Strategy.Constant(new List<Line>())));
}
```

## Use the type in generic code only

The generator looks for `[PropertyTest]` parameters and calls of `Strategy.For<T>` with a type. It can't see which types a generic helper or base class gets. Name them in any file of the test project:

```csharp
[assembly: GenerateStrategy<Customer>]
```

The same line helps when `Strategy.For<T>()` throws because there is no strategy for a type.

## Move the attributes out of production code

`[GenerateStrategy]` on the type itself still works. It is handy to explore, and for types in the test project, but it makes your production code depend on Conjecture. To move it:

1. Remove `[GenerateStrategy]` and `[StrategyMaxDepth]` from the types, and `partial` if nothing else needs it.
2. Remove `[StrategyRange]`, `[StrategyStringLength]`, `[StrategySize]` and `[StrategyRegex]` from their parameters and properties. Write the same limits in a provider with [`[DefaultStrategy]`](#for-all-tests) in the test project.
3. Add `[DefaultStrategy]` to providers that you wrote for these types, if all tests should use them. Move them to the test project.
4. In the tests, remove `[From<OrderStrategyProvider>]` and similar ones, because the generated class with that name is gone. The parameter needs no attribute.
5. Remove the package `Conjecture.Core` from the production project.
6. Build the test project. If a test then fails because there is no strategy, add an [`[assembly: GenerateStrategy<T>]`](#use-the-type-in-generic-code-only) for that type.

Step 2 is only one class for each type with limits:

| Before, on the type | Now, in the provider |
|---|---|
| `[StrategyRange(1, 100)] int Quantity` | `.Override(x => x.Quantity, Strategy.Integers(1, 100))` |
| `[StrategyStringLength(1, 50)] string Name` | `.Override(x => x.Name, Strategy.Strings(minLength: 1, maxLength: 50))` |
| `[StrategySize(1, 10)] List<string> Tags` | `.Override(x => x.Tags, Strategy.Lists(Strategy.Strings(), 1, 10))` |
| `[StrategyRegex("[A-Z]{3}")] string Code` | `.Override(x => x.Code, Strategy.Matching("[A-Z]{3}"))` |

Move all types that contain each other at the same time. A type that still has `[GenerateStrategy]` in another project doesn't use a `[DefaultStrategy]` of the test project for the types in it.

## Limits

- Only public types and constructors are used, or internal ones that the test project can see through `InternalsVisibleTo`
- For an abstract class or interface, the generator looks for the types in the project of that class or interface
- A collection property without a `set` stays empty, unless the constructor fills it

Write a provider with `[DefaultStrategy]` for these.

## See also

- [How to use Strategy.For&lt;T&gt;()](use-generate-for.md): replace the strategy of single properties
- [Reference: Attributes](../reference/attributes.md): `[DefaultStrategy]`, `[GenerateStrategy]` and `[From<T>]`
- [Reference: Strategy.For&lt;T&gt;()](../reference/generate-for.md): supported types and build errors
