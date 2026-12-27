# How to generate data outside tests

Any strategy can generate values without a test runner. Use that for seed data, benchmark inputs, fixtures, or any other place that needs random but reproducible values.

## Generate a list of values

```csharp
using Conjecture;

// 100 random integers
IReadOnlyList<int> ints = Strategy.Integers<int>(1, 1000).Sample(100);

// 50 random strings
IReadOnlyList<string> names = Strategy.Strings(minLength: 3, maxLength: 20).Sample(50);
```

## Generate a single value

```csharp
int value = Strategy.Integers<int>(0, int.MaxValue).Sample();
string name = Strategy.Strings(minLength: 1, maxLength: 50).Sample();
```

## Pin the seed for reproducibility

Call `WithSeed` first:

```csharp
// Always produces the same 100 integers
IReadOnlyList<int> reproducible = Strategy.Integers<int>(1, 1000).WithSeed(0xDEADBEEF).Sample(100);
```

The values stay the same as long as you use the same version of Conjecture. Another version can give others, so save the data to a file if it must never change. See [Seeds](../reference/versions.md#seeds).

## Stream values lazily

`Stream(count)` returns an `IEnumerable<T>` that generates values on demand:

```csharp
IEnumerable<string> emails = Strategy.EmailAddressStrings().Stream(10_000);

foreach (string email in emails)
{
    // Process each value without loading all 10,000 into memory
}
```

## Use with custom strategies

This works with any `Strategy<T>`, including composed and custom ones:

```csharp
Strategy<Person> personStrategy =
    from name in Strategy.Strings(minLength: 1, maxLength: 50)
    from age in Strategy.Integers<int>(18, 99)
    select new Person(name, age);

IReadOnlyList<Person> people = personStrategy.Sample(500);
```

## Export to JSON

Use `System.Text.Json` to write generated data to a file:

```csharp
using System.Text.Json;

await using FileStream file = File.Create("seed-data.json");
await JsonSerializer.SerializeAsync(file, personStrategy.Stream(1000));
```

For one JSON object per line (JSONL):

```csharp
IEnumerable<string> lines = personStrategy.Stream(1000).Select(person => JsonSerializer.Serialize(person));
await File.WriteAllLinesAsync("seed-data.jsonl", lines);
```

## Generate full-Unicode text

About half of the texts of `Strategy.Strings()` have some letters of other languages, emoji, line breaks or tabs. `Strategy.Runes()` covers every character of Unicode, so build strings from those when you need all of them:

```csharp
using System.Text;
using Conjecture;

Strategy<string> unicodeText =
    from runes in Strategy.Lists(Strategy.Runes(), minSize: 1, maxSize: 32)
    select string.Concat(runes.Select(r => r.ToString()));

IReadOnlyList<string> samples = unicodeText.Sample(100);
```

Runes shrink toward U+0000, so failing cases collapse to the smallest reproducer.

## See also

- [Tutorial 7: Data Generation](../tutorials/07-data-generation.md) — walkthrough with a complete example
- [Reference: Strategies](../reference/strategies.md) — all `Strategy.*` factory methods
