# How to generate data outside tests

Strategies also work without a test, for example for seed data or benchmarks. [Tutorial 7](../tutorials/07-data-generation.md) shows it step by step.

## Generate values

A list:

```csharp
using Conjecture;

// 100 random integers
IReadOnlyList<int> ints = Strategy.Integers<int>(1, 1000).Sample(100);

// 50 random strings
IReadOnlyList<string> names = Strategy.Strings(minLength: 3, maxLength: 20).Sample(50);
```

One value:

```csharp
int value = Strategy.Integers<int>(0, int.MaxValue).Sample();
string name = Strategy.Strings(minLength: 1, maxLength: 50).Sample();
```

Values one by one, without keeping them all in memory:

```csharp
IEnumerable<string> emails = Strategy.EmailAddressStrings().Stream(10_000);

foreach (string email in emails)
{
    // Process each value without loading all 10,000 into memory
}
```

This works with your own strategies too:

```csharp
Strategy<Person> personStrategy =
    from name in Strategy.Strings(minLength: 1, maxLength: 50)
    from age in Strategy.Integers<int>(18, 99)
    select new Person(name, age);

IReadOnlyList<Person> people = personStrategy.Sample(500);
```

## Get the same values each time

```csharp
// Always produces the same 100 integers
IReadOnlyList<int> reproducible = Strategy.Integers<int>(1, 1000).WithSeed(0xDEADBEEF).Sample(100);
```

Another version of Conjecture can give other values. If the data must never change, save it to a file. See [Seeds](../reference/versions.md#seeds).

## Write to a file

As JSON:

```csharp
using System.Text.Json;

await using FileStream file = File.Create("seed-data.json");
await JsonSerializer.SerializeAsync(file, personStrategy.Stream(1000));
```

With one object per line (JSONL):

```csharp
IEnumerable<string> lines = personStrategy.Stream(1000).Select(person => JsonSerializer.Serialize(person));
await File.WriteAllLinesAsync("seed-data.jsonl", lines);
```

## Generate text with all of Unicode

`Strategy.Strings()` has only some letters of other languages and emoji. For every character, use `Strategy.Runes()`:

```csharp
using System.Text;
using Conjecture;

Strategy<string> unicodeText =
    from runes in Strategy.Lists(Strategy.Runes(), minSize: 1, maxSize: 32)
    select string.Concat(runes.Select(r => r.ToString()));

IReadOnlyList<string> samples = unicodeText.Sample(100);
```

## See also

- [Reference: Strategies](../reference/strategies.md)
