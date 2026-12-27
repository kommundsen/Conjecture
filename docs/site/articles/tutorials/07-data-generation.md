# Tutorial 7: Data Generation Outside Tests

In previous tutorials you used Conjecture strategies inside `[PropertyTest]` tests. This tutorial shows how to use the same strategies outside a test runner — to generate seed data, populate a database, or create fixture files.

## Prerequisites

- Completed [Tutorial 2](02-strategies-and-composition.md) (strategies and composition)
- A .NET 10 project (console app, script, or test utility)

## Install the package

```bash
dotnet add package Conjecture.Core
```

## Define a strategy

We'll generate people with names and ages:

```csharp
using Conjecture;

Strategy<Person> personStrategy =
    from name in Strategy.Strings(minLength: 2, maxLength: 30)
    from age in Strategy.Integers<int>(18, 99)
    select new Person(name, age);

public record Person(string Name, int Age);
```

## Generate a list

`Sample(count)` generates a list:

```csharp
IReadOnlyList<Person> people = personStrategy.Sample(100);

foreach (Person person in people)
{
    Console.WriteLine($"{person.Name}, age {person.Age}");
}
```

Run this and you get 100 different people with random names and ages.

## Make it reproducible

Pin the seed to get the same 100 people every time:

```csharp
IReadOnlyList<Person> people = personStrategy.WithSeed(0xABCD1234).Sample(100);
```

The seed is a `ulong`. Any value works; the same value always produces the same output.

## Generate a single value

`Sample()` returns one value:

```csharp
Person person = personStrategy.Sample();
```

## Write to a JSON file

Use `System.Text.Json` to write a JSON file:

```csharp
using System.Text.Json;

await using FileStream file = File.Create("people.json");
await JsonSerializer.SerializeAsync(file, personStrategy.Stream(1000));
```

Open `people.json` and you'll see a JSON array of 1,000 people.

## Write JSONL for large datasets

For large datasets, JSONL (one JSON object per line) is more efficient to process:

```csharp
IEnumerable<string> lines = personStrategy.Stream(1000).Select(person => JsonSerializer.Serialize(person));
await File.WriteAllLinesAsync("people.jsonl", lines);
```

## Use with more complex strategies

This works with any `Strategy<T>` — composed, recursive, or custom:

```csharp
// Nested types
[GenerateStrategy]
public partial record Address(string Street, string City, int ZipCode);

[GenerateStrategy]
public partial record Customer(string Name, Address ShippingAddress);

IReadOnlyList<Customer> customers = Strategy.For<Customer>().Sample(500);
```

## Stream values lazily

`Stream(count)` generates values on demand — useful for large counts or processing pipelines:

```csharp
IEnumerable<Person> stream = personStrategy.Stream(10_000);

// Process without loading all 10,000 into memory
foreach (Person person in stream)
{
    // Insert into database, write to file, etc.
}
```

## Key takeaways

- `Sample(count)` generates a list, `Sample()` one value, and `Stream(count)` values on demand
- `WithSeed(seed)` gives the same output each time, [with the same version of Conjecture](../reference/versions.md#seeds)
- `System.Text.Json` writes generated data to files
- Any `Strategy<T>` works — including composed, recursive, and `[GenerateStrategy]`-derived strategies

## Next

- [How to generate data outside tests](../how-to/use-data-gen.md) — quick reference
- [Reference: Strategies](../reference/strategies.md) — all `Strategy.*` methods
