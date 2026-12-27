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
| `ExportReproduction` | `bool` | `false` | Write shrunk counterexample to file on failure |
| `ReproductionPath` | `string` | `".conjecture/repros/"` | Output directory for repro files |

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
    from customerId in Strategy.Integers<int>(1, 10_000)
    from items in Strategy.Lists(Strategy.Strings(1, 30), minSize: 1)
    select new Order(customerId, items);
```

The factory method must be `static`, return `Strategy<T>` where `T` matches the parameter type, and take no parameters.

## `[Sample]`

Provides explicit test cases that run before generated examples.

**Valid targets:** `[PropertyTest]` methods. Can be applied multiple times.

```csharp
[PropertyTest]
[Sample(0)]
[Sample(int.MaxValue)]
[Sample(int.MinValue + 1)]
public bool Abs_is_non_negative(int value)
{
    Property.Assume(value != int.MinValue);
    return Math.Abs(value) >= 0;
}
```

Multiple `[Sample]` attributes are run in declaration order before any generated examples. If an `[Sample]` violates the property, the test fails immediately with the explicit value (no shrinking needed).

`[Sample]` accepts `params object?[]` — pass one argument per parameter:

```csharp
[PropertyTest]
[Sample("hello", 5)]
[Sample("", 0)]
public bool String_length_matches(string s, int expected)
{
    return s.Length == expected;
}
```

## `[GenerateStrategy]`

Marks a type for the source generator to derive an `IStrategyProvider<T>` implementation at compile time.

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

See [How to use source generators](../how-to/use-source-generators.md) for full usage and supported types.

## Constraint attributes

Applied to the parameters of a `[PropertyTest]` method, or to constructor parameters and `init` properties of `[GenerateStrategy]` types, to limit the generated values. See [Reference: Strategy.For&lt;T&gt;()](generate-for.md) for the full attribute reference.

| Attribute | Target | Effect |
|---|---|---|
| `[StrategyRange(min, max)]` | Numeric parameters | Constrains generated value to [`min`, `max`] |
| `[StrategyStringLength(min, max)]` | `string` parameters | Constrains generated string length |
| `[StrategyRegex(pattern)]` | `string` parameters | Constrains generated strings to match the pattern |
| `[StrategyMaxDepth(n)]` | The type itself | Caps recursive generation depth to `n` |

## `[assembly: ConjectureSettings]`

Sets the defaults for every `[PropertyTest]` test and `Property.ForAll` call in the assembly. A value on the test's own `[PropertyTest]` wins, and so do settings passed to `ForAll`. See [Reference: Settings](settings.md) for all properties.

```csharp
// In any .cs file in your test project:
[assembly: ConjectureSettings(MaxExamples = 1000, SaveExamples = false)]
```
