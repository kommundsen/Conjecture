# Tutorial 7: Data Generation Outside Tests

Strategies also work without a test, for example to fill a database. You need a project for .NET 10 or later with this package:

```bash
dotnet add package Conjecture.Core
```

## Create a strategy

```csharp
using Conjecture;

Strategy<Person> personStrategy =
    from name in Strategy.Strings(minLength: 2, maxLength: 30)
    from age in Strategy.Integers<int>(18, 99)
    select new Person(name, age);

public record Person(string Name, int Age);
```

## Generate values

`Sample(count)` gives a list:

```csharp
IReadOnlyList<Person> people = personStrategy.Sample(100);

foreach (Person person in people)
{
    Console.WriteLine($"{person.Name}, age {person.Age}");
}
```

`Sample()` gives one value:

```csharp
Person person = personStrategy.Sample();
```

`Stream(count)` generates the values while you read them, so they don't all have to fit in memory:

```csharp
IEnumerable<Person> stream = personStrategy.Stream(10_000);

// Process without loading all 10,000 into memory
foreach (Person person in stream)
{
    // Insert into database, write to file, etc.
}
```

## Get the same values each time

```csharp
IReadOnlyList<Person> people = personStrategy.WithSeed(0xABCD1234).Sample(100);
```

The seed can be any `ulong`. It gives the same values [with the same version of Conjecture](../reference/versions.md#seeds).

## Write to a file

As JSON:

```csharp
using System.Text.Json;

await using FileStream file = File.Create("people.json");
await JsonSerializer.SerializeAsync(file, personStrategy.Stream(1000));
```

With one object per line (JSONL):

```csharp
IEnumerable<string> lines = personStrategy.Stream(1000).Select(person => JsonSerializer.Serialize(person));
await File.WriteAllLinesAsync("people.jsonl", lines);
```

## Use your own types

```csharp
// Nested types
public record Address(string Street, string City, int ZipCode);

public record Customer(string Name, Address ShippingAddress);

IReadOnlyList<Customer> customers = Strategy.For<Customer>().Sample(500);
```

## See also

- [How to generate data outside tests](../how-to/use-data-gen.md)
- [Reference: Strategies](../reference/strategies.md)
