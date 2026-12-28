# Tutorial 6: Advanced Patterns

This tutorial covers advanced Conjecture features: source generators, the example database, assembly-level settings, and testing patterns.

## Source Generators

The source generator (bundled in `Conjecture.Core`) auto-derives strategies for your types at compile time.

Mark a type with `[GenerateStrategy]`:

```csharp
using Conjecture;

[GenerateStrategy]
public partial record Address(string Street, string City, int ZipCode);
```

The source generator creates `AddressStrategyProvider : IStrategyProvider<Address>` using auto-resolved strategies for each constructor parameter. Use it:

```csharp
[PropertyTest]
public bool Addresses_have_street([From<AddressStrategyProvider>] Address addr)
{
    return addr.Street is not null;
}
```

Requirements:
- The type must be `partial`
- Must have an accessible constructor
- All constructor parameter types must have resolvable strategies

See [How to use source generators](../how-to/use-source-generators.md) for details.

## Roslyn Analyzers

Roslyn analyzers are bundled in `Conjecture.Core` and active automatically. Diagnostics:

| ID | Description |
|---|---|
| CON101 | `Where()` predicate likely rejects most values |
| CON102 | Sync-over-async (`.Result`, `.GetAwaiter().GetResult()`) inside `[PropertyTest]` |
| CON103 | Strategy bounds are inverted (`min > max`) |
| CON104 | `Property.Assume(false)` always skips |
| CON105 | `[GenerateStrategy]` provider exists but `[From<T>]` not used |
| CON107 | Non-deterministic operation in `[PropertyTest]` (e.g. `Guid.NewGuid()`, `DateTime.Now`) |
| CON108 | `Property.Assume` condition always true given strategy constraint |
| CON109 | No strategy found for `[PropertyTest]` parameter type |
| CON110 | Async `[PropertyTest]` method contains no `await` |
| CON111 | `Property.Maximize`/`Minimize` outside `[PropertyTest]` method |
| CON112 | `Property.ForAll` is not awaited |
| CON113 | Suggest named method (`.Positive()`, `.NonEmpty()`) instead of `.Where()` |
| CON114 | MSTest can't run this property |
| CON115 | `[From<T>]` or `[FromMethod]` doesn't fit the parameter |
| CON116 | `[Example]` or `[ExamplesFromMethod]` doesn't fit the parameters |
| CON117 | `[StrategyRange]` doesn't fit the type |
| CON118 | `Sample()` or `Stream()` inside a property |
| CON120 | `[StrategySize]` or `[StrategyStringLength]` can't work |

## The Example Database

When a test fails, Conjecture saves the example. Next time the test runs, it replays that input first — guaranteeing the bug is caught immediately without waiting for random generation to rediscover it.

Each example is a small text file next to its test, such as `StackTests.Push_then_pop.conjecture.txt` beside `StackTests.cs`.

### Workflow

1. Test fails → failing example saved in a file
2. You fix the bug
3. The next run replays the example, sees that it passes, and deletes the file
4. Add the input as an `[Example]` if you want to keep testing it

### CI Considerations

You decide whether CI knows the examples:
- **Commit the files** — CI then replays failures that are still open
- **Ignore them** — add `*.conjecture.txt` to `.gitignore`
- **Save none** — `[assembly: ConjectureSettings(SaveExamples = false)]`

## Assembly-Level Settings

Override defaults for all tests in an assembly:

```csharp
[assembly: ConjectureSettings(MaxExamples = 500, UseTargeting = false)]
```

Per-test `[PropertyTest]` attributes take precedence over assembly-level settings.

## Explicit Examples

`[Example]` runs specific inputs before generated ones:

```csharp
[PropertyTest]
[Example("")]
[Example("  ")]
[Example("normal input")]
public bool Trim_handles_edge_cases(string input)
{
    var trimmed = input.Trim();
    return trimmed.Length <= input.Length;
}
```

An attribute can't hold a record. Put such examples in a method, and name it with [`[ExamplesFromMethod]`](../reference/attributes.md#examplesfrommethod):

```csharp
[PropertyTest]
[ExamplesFromMethod(nameof(PastFailures))]
public void Total_is_never_negative(Order order) { ... }

private static IEnumerable<Order> PastFailures() => [new Order("A1", Total: 0)];
```

Use explicit examples for:
- Known edge cases (empty, null, boundary values)
- Regression tests from past failures
- Documentation by example

## Async Properties

Property methods can be `async`:

```csharp
[PropertyTest]
public async Task<bool> Api_returns_valid_response(int id)
{
    Property.Assume(id > 0);
    var response = await _client.GetAsync($"/api/items/{id}");
    return response.StatusCode != System.Net.HttpStatusCode.InternalServerError;
}
```

## Testing Patterns

### Roundtrip / Serialization

```csharp
[PropertyTest]
public bool Json_roundtrip(MyType value)
{
    var json = JsonSerializer.Serialize(value);
    var deserialized = JsonSerializer.Deserialize<MyType>(json);
    return value == deserialized;
}
```

### Invariants

```csharp
[PropertyTest]
public bool Set_union_contains_both(
    List<int> a,
    List<int> b)
{
    var union = new HashSet<int>(a);
    union.UnionWith(b);
    return a.All(union.Contains) && b.All(union.Contains);
}
```

### Oracle / Reference Implementation

```csharp
[PropertyTest]
public bool Custom_sort_matches_linq(List<int> items)
{
    var expected = items.OrderBy(x => x).ToList();
    var actual = MySort.Sort(items);
    return expected.SequenceEqual(actual);
}
```

### Idempotence

```csharp
[PropertyTest]
public bool Normalize_is_idempotent(string input)
{
    var once = Normalize(input);
    var twice = Normalize(once);
    return once == twice;
}
```

## Further Reading

- [Reference: Settings](../reference/settings.md) — all settings
- [How to use source generators](../how-to/use-source-generators.md) — `[GenerateStrategy]` in depth
- [Reference: Analyzers](../reference/analyzers.md) — all diagnostic rules
- <xref:Conjecture?text=API+Reference> — generated docs
