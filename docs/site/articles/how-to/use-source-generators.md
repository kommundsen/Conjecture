# How to use source generators

Conjecture includes a Roslyn incremental source generator (bundled in `Conjecture.Core`) that derives `IStrategyProvider<T>` implementations from your types at compile time. No additional packages needed.

## Mark a type with `[GenerateStrategy]`

```csharp
using Conjecture;

[GenerateStrategy]
public partial record Person(string Name, int Age);
```

The generator emits a `PersonStrategyProvider` class that implements `IStrategyProvider<Person>`:

```csharp
// Auto-generated
public sealed class PersonStrategyProvider : IStrategyProvider<Person>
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
public bool People_have_names([From<PersonStrategyProvider>] Person person)
{
    return person.Name is not null;
}
```

## Requirements

- The type must be `partial` (the generator emits companion code alongside it)
- Must have at least one accessible constructor
- All constructor parameter types must have auto-resolvable strategies: primitives, strings, collections, enums, or other `[GenerateStrategy]` types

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

| Category | Examples |
|---|---|
| Integer types | `int`, `long`, `byte`, `short`, `uint`, `ulong`, etc. |
| Floating point | `double`, `float` |
| Other primitives | `bool`, `string`, `char` |
| Nullable value types | `int?`, `double?`, etc. |
| Enums | Any `enum` type |
| Collections | `List<T>`, `IReadOnlyList<T>` (with supported element type) |
| Nested `[GenerateStrategy]` | Other types marked with `[GenerateStrategy]` |

## Generator diagnostics

| ID | Severity | Description |
|---|---|---|
| CON200 | Error | No accessible constructor found |
| CON201 | Error | Type is not `partial` |
| CON202 | Warning | Parameter type has no resolvable strategy |

## See also

- [How to use Strategy.For&lt;T&gt;()](use-generate-for.md) — overrides, constraint attributes, recursive types
- [Reference: Strategy.For&lt;T&gt;()](../reference/generate-for.md) — attribute table, primitive mapping, diagnostics
- [Reference: Analyzers](../reference/analyzers.md) — runtime analyzer rules (CON100–CON111, CJ0050)
- [Reference: Attributes](../reference/attributes.md) — `[GenerateStrategy]`, `[From<T>]` full reference
