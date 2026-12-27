# How to use source generators

Conjecture includes a Roslyn incremental source generator (bundled in `Conjecture.Core`) that derives `IStrategyProvider<T>` implementations from your types at compile time. No additional packages needed.

## Mark a type with `[GenerateStrategy]`

```csharp
using Conjecture;

[GenerateStrategy]
public partial record Person(string Name, int Age);
```

The generator emits a `PersonStrategyProvider` class that implements `IStrategyProvider<Person>`:

<!-- sample: not compiled, a simplified copy of what the generator writes -->
```csharp
// Auto-generated
internal sealed class PersonStrategyProvider : IStrategyProvider<Person>
{
    public Strategy<Person> Create() =>
        Strategy.Compose<Person>(ctx =>
        {
            var name = ctx.Generate(/* resolved strategy for string */);
            var age = ctx.Generate(/* resolved strategy for int */);
            return new Person(name, age);
        });
}
```

## Use it in tests

```csharp
[PropertyTest]
public void Person_SurvivesARoundTrip(Person person)
{
    string json = JsonSerializer.Serialize(person);

    Assert.Equal(person, JsonSerializer.Deserialize<Person>(json));
}
```

## Requirements

- The type must be `partial` (the generator emits companion code alongside it)
- Must have a public constructor. With several, the one with the most parameters is used
- Every constructor parameter must have a [supported type](../reference/generate-for.md#supported-types)

## Nested types

`[GenerateStrategy]` types can reference each other — the generator resolves them automatically:

```csharp
[GenerateStrategy]
public partial record Address(string Street, string City, int ZipCode);

[GenerateStrategy]
public partial record Customer(string Name, Address ShippingAddress);
```

When generating `Customer`, the generator uses `AddressStrategyProvider` to produce the `ShippingAddress` parameter.

## Classes and structs

Works with records, classes, and structs — any type with a constructor:

```csharp
[GenerateStrategy]
public partial class Order
{
    public Order(int id, string product, int quantity) { /* ... */ }
}

[GenerateStrategy]
public partial struct Point
{
    public Point(double x, double y) { /* ... */ }
}
```

## Supported parameter types

Numbers, strings, dates, `Guid`, enums, nullable types, collections, tuples, C# unions, and other types with `[GenerateStrategy]`. [Supported types](../reference/generate-for.md#supported-types) has the full list.

A type can contain itself directly, such as `Node? Next`. A type that contains a collection of itself, such as `List<Node>`, isn't supported and gives CON202. Write a provider with `Strategy.Recursive` for it, see [How to generate recursive structures](generate-recursive-structures.md).

## Generator diagnostics

| ID | Severity | Description |
|---|---|---|
| CON200 | Error | No accessible constructor found |
| CON201 | Error | Type is not `partial` |
| CON202 | Warning | Parameter type has no strategy, so none is generated for this type either |

[Reference: Analyzers](../reference/analyzers.md#source-generator-diagnostics) lists the others.

## See also

- [How to use Strategy.For&lt;T&gt;()](use-generate-for.md) — overrides, constraint attributes, recursive types
- [Reference: Strategy.For&lt;T&gt;()](../reference/generate-for.md) — attribute table, primitive mapping, diagnostics
- [Reference: Analyzers](../reference/analyzers.md) — all rules, CON101–CON313
- [Reference: Attributes](../reference/attributes.md) — `[GenerateStrategy]`, `[From<T>]` full reference
