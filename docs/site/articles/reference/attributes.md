# Attributes reference

## `[PropertyTest]`

Marks a test method as a property-based test. Replaces `[Fact]`, `[Test]`, or `[TestMethod]` depending on the framework.

**Valid targets:** Public instance methods on public test classes.

**Valid return types:** `void`, `Task`, `ValueTask`, `bool`, `Task<bool>`, `ValueTask<bool>`. A property that returns `false` fails.

MSTest rejects test methods that return a value, so use `void`, `Task` or `ValueTask` there.

```csharp
[PropertyTest]
public bool Addition_is_commutative(int a, int b) => a + b == b + a;

[PropertyTest]
public void Reverse_preserves_length(List<int> xs)
{
    Assert.Equal(xs.Count, xs.AsEnumerable().Reverse().Count());
}

[PropertyTest]
public async Task<bool> Api_returns_200(int id)
{
    Property.Assume(id > 0);
    var response = await _client.GetAsync($"/items/{id}");
    return response.IsSuccessStatusCode;
}
```

**Properties:**

| Property | Type | Default | Description |
|---|---|---|---|
| `MaxExamples` | `int` | `100` | Number of examples to generate |
| `Seed` | `ulong` | not set | Pins the seed. Not set = random |
| `SaveExamples` | `bool` | `true` | Persist and replay failures |
| `DeadlineMilliseconds` | `int` | `0` | `0` = no deadline; otherwise per-example timeout in ms |
| `UseTargeting` | `bool` | `true` | Enable hill-climbing phase |
| `TargetingProportion` | `double` | `0.5` | Fraction of examples spent on targeting |
| `UseCodeConstants` | `bool` | `true` | Try the constants in the code that a test calls |
| `ExplainFailures` | `bool` | `true` | Say in the failure message which other values fail |
| `ReportMultipleBugs` | `bool` | `true` | Look for other bugs after the first failing example |
| `ExportReproduction` | `bool` | `false` | Write shrunk counterexample to file on failure |
| `ReproductionPath` | `string` | `".conjecture/repros/"` | Folder for repro files. A relative path starts at the project folder. Start the name of the folder with a dot, or the next build [compiles the files too](../how-to/export-repros.md#configure-the-output-path) |

## `[From<TProvider>]`

Specifies a custom `IStrategyProvider<T>` for a parameter.

**Valid targets:** `[PropertyTest]` method parameters.

```csharp
public sealed class PositiveInts : IStrategyProvider<int>
{
    public Strategy<int> Create() => Strategy.Integers<int>(1, int.MaxValue);
}

[PropertyTest]
public bool Positive_ints_are_positive([From<PositiveInts>] int value) => value > 0;
```

`TProvider` must implement `IStrategyProvider<T>` where `T` matches the parameter type. The provider must have a public parameterless constructor.

## `[FromMethod]`

Specifies a static factory method on the test class that returns a `Strategy<T>` for a parameter.

**Valid targets:** `[PropertyTest]` method parameters.

```csharp
[PropertyTest]
public bool Orders_have_items([FromMethod(nameof(CreateOrderStrategy))] Order order)
{
    return order.Items.Count > 0;
}

private static Strategy<Order> CreateOrderStrategy() =>
    from id in Strategy.Strings(minLength: 1, maxLength: 10)
    from items in Strategy.Lists(Strategy.For<Line>(), minSize: 1)
    select new Order(id, items);
```

The factory method must be `static`, return `Strategy<T>` where `T` matches the parameter type, and take no parameters.

## `[Example]`

Provides explicit test cases that run before generated examples.

**Valid targets:** `[PropertyTest]` methods. Can be applied multiple times.

```csharp
[PropertyTest]
[Example(0)]
[Example(int.MaxValue)]
[Example(int.MinValue + 1)]
public bool Abs_is_non_negative(int value)
{
    Property.Assume(value != int.MinValue);
    return Math.Abs(value) >= 0;
}
```

Multiple `[Example]` attributes are run in declaration order before any generated examples. If an `[Example]` violates the property, the test fails immediately with the explicit value (no shrinking needed).

`[Example]` accepts `params object?[]` — pass one argument per parameter:

```csharp
[PropertyTest]
[Example("hello", 5)]
[Example("", 0)]
public bool String_length_matches(string s, int expected)
{
    return s.Length == expected;
}
```

C# allows only a few types in an attribute. For the other ones, write a value that can be converted:

| Parameter | In `[Example]` |
|---|---|
| `decimal`, `Int128` and other numbers | A number or text: `9.99`, `"0.1"` |
| `DateOnly`, `DateTime`, `TimeSpan`, `Guid`, `Uri` and other types with a `Parse` method | Text: `"2026-02-28"`, `"01:30:00"` |
| Arrays, lists, sets and other collections with one type of item | An array: `new[] { 1, 2, 3 }`, `new[] { "2026-02-28" }` |

Text is read the same way on every machine. A `DateTimeOffset` without an offset is in UTC.

```csharp
[PropertyTest]
[Example("2026-02-28", 9.99, new[] { 1, 2, 3 })]
public void Total_is_positive(DateOnly date, decimal price, List<int> quantities) { ... }
```

A record that has no `Parse` method can't be written like this. Use [`[ExamplesFromMethod]`](#examplesfrommethod) for it. An example that doesn't fit the parameters is a build error, [CON116](analyzers.md#con116-example-doesnt-fit-the-parameters).

## `[ExamplesFromMethod]`

Runs the examples that a method on the test class returns, before generated ones. Use it for values that `[Example]` can't hold, such as records, or to use the same examples for several properties. It does what `[MemberData]` does in xUnit, `[TestCaseSource]` in NUnit and `[DynamicData]` in MSTest.

**Valid targets:** `[PropertyTest]` methods. Can be applied multiple times, also together with `[Example]`. They all run in the order they are written.

```csharp
[PropertyTest]
[ExamplesFromMethod(nameof(PastFailures))]
public void Total_is_never_negative(Order order)
{
    Assert.True(order.Total >= 0);
}

private static IEnumerable<Order> PastFailures() =>
[
    new Order("A1", []),
    new Order("B2", [new Line("Book", Quantity: 0, Price: 9.99m)]),
];
```

For a property with several parameters, return a tuple for each example:

```csharp
[PropertyTest]
[ExamplesFromMethod(nameof(Discounts))]
public void Discount_never_raises_the_total(Order order, decimal discount) { ... }

private static IEnumerable<(Order, decimal)> Discounts() =>
[
    (new Order("A1", []), 0.5m),
    (new Order("B2", []), 1m),
];
```

The method must be `static`, take no parameters, and return an `IEnumerable<T>`, such as an array or a list. `T` must be the type of the parameter, or a tuple with the types of all parameters. Values are not converted as in `[Example]`, so an `int` doesn't fit a `long`. A method that doesn't fit is a build error, [CON116](analyzers.md#con116-example-doesnt-fit-the-parameters). The test fails if the method throws or returns no examples.

The attribute only adds examples. The parameters still need a [strategy](generate-for.md#supported-types) for the generated ones. For a record, Conjecture makes one itself.

## `[DefaultStrategy]`

Makes a provider the default for its type. All `[PropertyTest]` parameters and `Strategy.For<T>()` use it, also for that type inside other types.

**Valid targets:** Classes in the test project, or in a library for tests, that implement `IStrategyProvider<T>` for a type of your own.

```csharp
public record Price(decimal Amount, string Currency);

[DefaultStrategy]
public class Prices : IStrategyProvider<Price>
{
    public Strategy<Price> Create() => Strategy.For<Price>(price => price
        .Override(x => x.Amount, Strategy.Decimals(0, 10_000))
        .Override(x => x.Currency, Strategy.ElementOf(["EUR", "NOK"])));
}
```

Inside `Create`, `Strategy.For<Price>` gives the strategy from the source generator. `[From<T>]` and `[FromMethod]` on a parameter win over the default. A class that can't be used is a build error, [CON314](generate-for.md#con314-defaultstrategy-cant-be-used).

## `[assembly: GenerateStrategy<T>]`

Writes a strategy for a type that the source generator can't see in the tests, because only generic code uses it.

**Valid targets:** The assembly of the test project. Can be applied multiple times.

```csharp
[assembly: GenerateStrategy<Price>]
```

## `[GenerateStrategy]`

Marks a type for the source generator to derive an `IStrategyProvider<T>` implementation at compile time. A type that a test uses doesn't need it. It is for types in the test project that have limits as attributes, and to explore. It makes production code depend on Conjecture, see [how to move it out](../how-to/use-source-generators.md#move-the-attributes-out-of-production-code).

**Valid targets:** Classes, structs, and records with accessible constructors.

```csharp
[GenerateStrategy]
public partial record Address(string Street, string City, int ZipCode);
```

The source generator emits `AddressStrategyProvider : IStrategyProvider<Address>` alongside the type. The generated class is `internal sealed` and lives in the same namespace.

Requirements:
- Type must be `partial`
- Must have at least one accessible constructor
- All constructor parameter types must have auto-resolvable strategies

See [How to generate values of your own types](../how-to/use-source-generators.md) for types without the attribute.

## Constraint attributes

Applied to the parameters of a `[PropertyTest]` method, or to constructor parameters and `init` properties of `[GenerateStrategy]` types, to limit the generated values. See [Reference: Strategy.For&lt;T&gt;()](generate-for.md) for the full attribute reference.

| Attribute | Target | Effect |
|---|---|---|
| `[StrategyRange(min, max)]` | Numbers, dates and times | Constrains generated value to [`min`, `max`] |
| `[StrategyStringLength(min, max)]` | `string` parameters | Constrains generated string length |
| `[StrategySize(min, max)]` | Arrays, lists, sets and dictionaries | Limits the number of items |
| `[StrategyRegex(pattern)]` | `string` parameters | Constrains generated strings to match the pattern |
| `[StrategyMaxDepth(n)]` | The type itself | Caps recursive generation depth to `n` |

A parameter can have one attribute that chooses its values: `[From<T>]`, `[FromMethod]`, `[StrategyRange]`, `[StrategyStringLength]`, `[StrategySize]` or `[StrategyRegex]`. Two of them are error [CON115](analyzers.md#con115-parameter-has-no-strategy-of-its-type). To limit the length of text that matches a pattern, write the length in the pattern: `[a-z]{2,8}`.

## `[assembly: ConjectureSettings]`

Sets the defaults for every `[PropertyTest]` test and `Property.ForAll` call in the assembly. A value on the test's own `[PropertyTest]` wins, and so do settings passed to `ForAll`. See [Reference: Settings](settings.md) for all properties.

```csharp
// In any .cs file in your test project:
[assembly: ConjectureSettings(MaxExamples = 1000, SaveExamples = false)]
```
