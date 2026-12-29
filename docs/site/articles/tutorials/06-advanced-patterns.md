# Tutorial 6: Advanced Patterns

## Ideas for properties

### Write and read

What you write should be the same when you read it back:

```csharp
[PropertyTest]
public bool Json_roundtrip(MyType value)
{
    var json = JsonSerializer.Serialize(value);
    var deserialized = JsonSerializer.Deserialize<MyType>(json);
    return value == deserialized;
}
```

### Something that is always true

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

### Compare with a simpler version

```csharp
[PropertyTest]
public bool Custom_sort_matches_linq(List<int> items)
{
    var expected = items.OrderBy(x => x).ToList();
    var actual = MySort.Sort(items);
    return expected.SequenceEqual(actual);
}
```

[`Property.ForAllEqual`](../how-to/compare-old-and-new-code.md) does this for you, and shows the difference.

### Doing it twice changes nothing

```csharp
[PropertyTest]
public bool Normalize_is_idempotent(string input)
{
    var once = Normalize(input);
    var twice = Normalize(once);
    return once == twice;
}
```

## Async properties

```csharp
[PropertyTest]
public async Task<bool> Api_returns_valid_response(int id)
{
    Property.Assume(id > 0);
    var response = await _client.GetAsync($"/api/items/{id}");
    return response.StatusCode != System.Net.HttpStatusCode.InternalServerError;
}
```

## Fixed examples

`[Example]` runs an input before the generated ones. Use it for edge cases, and for bugs that you fixed:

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

## Saved examples

When a test fails, Conjecture saves the example in a file next to the test, and tries it first in the next run. When the test passes, it deletes the file. See [How to manage saved examples](../how-to/manage-example-database.md) for whether to commit the files.

## Settings for all tests

```csharp
[assembly: ConjectureSettings(MaxExamples = 500, UseTargeting = false)]
```

A value on `[PropertyTest]` wins over this one. See [Settings](../reference/settings.md).

## Your own types

A source generator writes strategies for the types in your tests:

```csharp
public record Address(string Street, string City, int ZipCode);

[PropertyTest]
public bool Addresses_have_street(Address address)
{
    return address.Street is not null;
}
```

See [How to generate values of your own types](../how-to/use-source-generators.md).

## Warnings in the build

Conjecture has analyzers that find common mistakes, such as a missing `await` or a parameter without a strategy. See [Analyzers](../reference/analyzers.md).

## Next

[Tutorial 7: Data Generation Outside Tests](07-data-generation.md)
