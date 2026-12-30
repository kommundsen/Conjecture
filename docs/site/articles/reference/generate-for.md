# Strategy.For&lt;T&gt;() reference

`Strategy.For<T>()` gives the default strategy of a type. This page also has the types that work, the attributes that limit values, and the build errors.

## `Strategy.For<T>()`

```csharp
// Returns the default strategy for T.
public static Strategy<T> For<T>();

// The same, but with other strategies for some properties.
public static Strategy<T> For<T>(Action<ForConfiguration<T>> configure);
```

`T` can be any type in [Supported types](#supported-types). For another type, the build fails with [the reason](#strategyfort-call-site-diagnostics). The second overload is for [your own types](#your-own-types).

## `ForConfiguration<T>`

The `cfg` in `Strategy.For<T>(cfg => ...)`.

```csharp
public ForConfiguration<T> Override<TProperty, TValue>(
    Expression<Func<T, TProperty>> selector,
    Strategy<TValue> strategy)
    where TValue : TProperty;
```

Uses `strategy` for one property. The others keep their default strategies.

```csharp
Strategy<Order> orders = Strategy.For<Order>(cfg => cfg
    .Override(o => o.Total, Strategy.Decimals(0m, 999.99m))
    .Override(o => o.Customer, Strategy.Strings(minLength: 1)));
```

Rules:

- `selector` must name a property of `T` itself, such as `o => o.Total`. Anything else, such as `o => o.Customer.Name`, throws a `ConjectureException` that says how to write it. So does a second override of the same property.
- The property must be one that the strategy sets. For another one, such as a calculated `Total`, the test stops with a `ConjectureException`.
- The strategy can give a more specific type than the property has. `Strategy.Lists(...)` works for an `IReadOnlyList<T>` property.

## Constraint attributes

Constraint attributes go on the parameters of a `[PropertyTest]` method, or on constructor parameters and `init` properties of `[GenerateStrategy]` types. For types in production code, use [overrides in a `[DefaultStrategy]`](../how-to/use-source-generators.md#limit-the-values) instead, so that they don't depend on Conjecture.

### `[StrategyRange]`

```csharp
[AttributeUsage(AttributeTargets.Parameter | AttributeTargets.Property)]
public sealed class StrategyRangeAttribute : Attribute
{
    public StrategyRangeAttribute(long min, long max);
    public StrategyRangeAttribute(ulong min, ulong max);
    public StrategyRangeAttribute(double min, double max);
    public StrategyRangeAttribute(string min, string max);
}
```

Limits a number, date or time to the values from `min` to `max`. Works for all number types of .NET, `BigInteger`, `DateOnly`, `TimeOnly`, `DateTime`, `DateTimeOffset` and `TimeSpan`. Write dates, times and exact decimals as text, because an attribute can't hold them. Text is read the same way on every machine.

A limit that the type doesn't have, such as 300 for a `byte`, is a build error, [CON117](analyzers.md#con117-strategyrange-doesnt-fit-the-type). `[Range]` from `System.ComponentModel.DataAnnotations` works too, and may have limits outside of the type.

```csharp
[GenerateStrategy]
public partial record Product(
    [StrategyRange(0.01, 9_999.99)] decimal Price,
    [StrategyRange(1, 500)] int Quantity,
    [StrategyRange("2026-01-01", "2026-12-31")] DateOnly Released);
```

### `[StrategyStringLength]`

```csharp
[AttributeUsage(AttributeTargets.Parameter | AttributeTargets.Property)]
public sealed class StrategyStringLengthAttribute(int minLength, int maxLength) : Attribute
```

Limits text to `minLength` to `maxLength` characters.

```csharp
[GenerateStrategy]
public partial record Customer(
    [StrategyStringLength(1, 100)] string Name,
    [StrategyStringLength(5, 254)] string Email);
```

### `[StrategySize]`

```csharp
[AttributeUsage(AttributeTargets.Parameter | AttributeTargets.Property)]
public sealed class StrategySizeAttribute(int minSize, int maxSize) : Attribute
```

Limits the number of items in an array, list, set or dictionary. Without it, a collection has 0 to 100 items. A collection never gets more than 100,000 items above `minSize`, however high `maxSize` is. The test output says when that limit applied. A wrong limit, or another type, is a build error, [CON120](analyzers.md#con120-strategysize-or-strategystringlength-cant-work).

```csharp
[GenerateStrategy]
public partial record Basket(
    [StrategySize(1, 10)] List<string> Products,
    [StrategySize(0, 3)] string[] Vouchers);
```

To limit the items too, use [`[FromMethod]`](attributes.md#frommethod) with `Strategy.Lists(Strategy.Integers(1, 6), minSize: 2, maxSize: 5)`.

### `[StrategyRegex]`

```csharp
[AttributeUsage(AttributeTargets.Parameter | AttributeTargets.Property)]
public sealed class StrategyRegexAttribute(string pattern) : Attribute
{
    public UnicodeCoverage UnicodeCoverage { get; set; } = UnicodeCoverage.Ascii;
}
```

Gives text that matches `pattern`. With [`UnicodeCoverage.Full`](regex-strategies.md#unicodecoverage), escapes such as `\d` also give characters outside ASCII.

```csharp
[GenerateStrategy]
public partial record PhoneNumber(
    [StrategyRegex(@"^\+\d{7,15}$")] string Value);
```

It can't be combined with `[StrategyStringLength]`, which is error [CON115](analyzers.md#con115-parameter-has-no-strategy-of-its-type). Write the length in the pattern instead: `[a-z]{2,8}`.

### `[StrategyMaxDepth]`

```csharp
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Struct)]
public sealed class StrategyMaxDepthAttribute(int maxDepth) : Attribute
```

Goes on the type, not on a parameter. Limits how deep a type can contain itself. Without it, that is 5. Types that contain each other should have it, or you get the warning [CON313](#con313-types-that-contain-each-other-without-strategymaxdepth).

```csharp
[GenerateStrategy]
[StrategyMaxDepth(4)]
public partial class TreeNode
{
    public TreeNode(int Value, TreeNode? Left, TreeNode? Right) { /* ... */ }
}
```

At the deepest level, the parts that can be `null` are `null`.

## Supported types

These work as a `[PropertyTest]` parameter, in `Strategy.For<T>()`, and as a part of your own types, without any attribute. They also work inside each other, such as `Dictionary<string, List<(int, Guid)>>`.

| Type | Default strategy |
|---|---|
| `bool` | `Strategy.Booleans()` |
| Integer types, also `nint`, `Int128` and their unsigned versions | `Strategy.Integers<T>()` (full range) |
| `BigInteger` | `Strategy.Integers(min, max)` with numbers of up to 255 bits, positive and negative |
| `Half`, `float` | `Strategy.Halves()`, `Strategy.Floats()` |
| `double` | `Strategy.Doubles()` |
| `decimal` | `Strategy.Decimals()` |
| `string` | `Strategy.Strings()` (length 0–20, half of them ASCII only) |
| `char` | `Strategy.Chars()` |
| `Guid` | `Strategy.Guids()` |
| `DateTime` | `Strategy.DateTimes()` |
| `DateTimeOffset` | `Strategy.DateTimeOffsets()` |
| `DateOnly` | `Strategy.DateOnlys()` |
| `TimeOnly` | `Strategy.TimeOnlys()` |
| `TimeSpan` | `Strategy.TimeSpans()` |
| `TimeZoneInfo` | `Strategy.TimeZones()` |
| `Rune`, `Index`, `Range`, `Version` | `Strategy.Runes()`, `Strategy.Indices()`, `Strategy.Ranges()`, `Strategy.Versions()` |
| `Uri`, `IPAddress`, `IPEndPoint`, `MailAddress` | See [Network strategies](network-strategies.md) |
| `T?` (value type) | `inner.OrNull()` (`null` in about 10%) |
| Enum `T` | `Strategy.Enums<T>()` |
| `T[]`, `List<T>`, `IEnumerable<T>`, and the other list interfaces | `Strategy.Lists(inner)` |
| `Queue<T>`, `Stack<T>`, `LinkedList<T>`, `Collection<T>`, `ObservableCollection<T>`, `ReadOnlyCollection<T>`, `Memory<T>`, `ReadOnlyMemory<T>` | Made from a list |
| `ConcurrentQueue<T>`, `ConcurrentStack<T>`, `ConcurrentBag<T>` | Made from a list |
| `ImmutableArray<T>`, `ImmutableList<T>`, `IImmutableList<T>`, `ImmutableQueue<T>`, `ImmutableStack<T>` | Made from a list |
| `HashSet<T>`, `ISet<T>`, `IReadOnlySet<T>` | `Strategy.Sets(inner)` |
| `ReadOnlySet<T>`, `ImmutableHashSet<T>`, `IImmutableSet<T>`, `FrozenSet<T>` | Made from a set |
| `SortedSet<T>`, `ImmutableSortedSet<T>` | A set. [The items need an order](#sorted-collections) |
| `Dictionary<K, V>`, `IDictionary<K, V>`, `IReadOnlyDictionary<K, V>` | `Strategy.Dictionaries(keys, values)` |
| `ReadOnlyDictionary<K, V>`, `OrderedDictionary<K, V>`, `ConcurrentDictionary<K, V>`, `ImmutableDictionary<K, V>`, `IImmutableDictionary<K, V>`, `FrozenDictionary<K, V>` | Made from a dictionary |
| `SortedDictionary<K, V>`, `SortedList<K, V>`, `ImmutableSortedDictionary<K, V>` | A dictionary. [The keys need an order](#sorted-collections) |
| `KeyValuePair<K, V>` | One key and one value |
| `JsonElement`, `JsonDocument`, `JsonNode`, `JsonValue`, `JsonArray`, `JsonObject` | [Any JSON](#json) |
| Tuples such as `(int, string)` | One value for each element |
| [Unions](#unions) | One of the case types |
| A type with a provider that has [`[DefaultStrategy]`](attributes.md#defaultstrategy) | That provider |
| [Your own types](#your-own-types) | Made from their parts |

A collection has 0 to 100 elements. [`[StrategySize]`](#strategysize) changes that.

## Your own types

Records, classes and structs from any referenced project need no attribute.

| Part | Values |
|---|---|
| Constructor | The public one with the most parameters. Internal ones count only if there is no public one and the test project can see them |
| Other public properties and fields | Set after the constructor, if they have a `set` or `init`. A `required` one too |
| `string?` and other nullable references | `null` in about 10% of the values |
| `[Range(1, 100)]` from `System.ComponentModel.DataAnnotations` | Limits the number |
| Abstract class or interface | One of the types in the same project that implement it |
| A type that contains itself | At most 5 levels deep. Collections of itself have 0 to 3 items |

A type that no test names, because only generic code uses it, needs [`[assembly: GenerateStrategy<T>]`](attributes.md#assembly-generatestrategyt).

## Sorted collections

A sorted collection compares its items or keys, so their type must implement `IComparable<T>` or `IComparable`. A `SortedSet<Uri>` has no strategy, because a `Uri` has no order. Two items that compare as equal count as one, also when their `Equals` says something else.

## JSON

The JSON types get any kind of value: `null`, `true` and `false`, whole numbers of up to 64 bits, other numbers, strings, arrays and objects. Arrays and objects have 0 to 5 items, and nest at most 4 deep. The names in an object are all different.

```csharp
[PropertyTest]
public void Any_json_can_be_written_and_read(JsonElement json)
{
    var text = JsonSerializer.Serialize(json);

    Assert.True(JsonElement.DeepEquals(json, JsonSerializer.Deserialize<JsonElement>(text)));
}
```

A failing example shrinks toward `null`. A `JsonNode` is never `null` itself, but an array or object can have `null` in it. For JSON of a certain shape, serialize a type of your own instead, as in [How to test JSON round trips](../how-to/test-json-round-trips.md).

## Unions

A C# 15 union needs no attribute, if each of its case types is a supported type:

<!-- sample: not compiled, unions need .NET 11 -->
```csharp
public union Expression(int, Add);

[GenerateStrategy]
public partial record Add(Expression Left, Expression Right);

[PropertyTest]
public void Simplifying_keeps_the_value(Expression expression)
{
    Assert.Equal(Evaluate(expression), Evaluate(Simplify(expression)));
}
```

Each case is as likely as the others, and a failing example shrinks toward the first one. A union can contain itself, as here. It nests at most 5 deep, so at least one case must not contain the union.

## Closed hierarchies

A C# 15 `closed` class is abstract, so it works like [any abstract class](../how-to/use-sealed-hierarchy-strategies.md) and needs no attribute:

<!-- sample: not compiled, closed classes need .NET 11 -->
```csharp
public closed record JobStatus;
public record Queued : JobStatus;
public record Running(int PercentComplete) : JobStatus;
public record Failed(string Error) : JobStatus;

[PropertyTest]
public void Every_status_has_a_text(JobStatus status)
{
    Assert.NotEmpty(Describe(status));
}
```

The compiler allows direct subclasses only in the project of the closed class, which is where Conjecture looks. Three things can still be missing from the test:

- An `internal` or `private` subclass, if the test project can't see it. The warning [CON315](#con315-closed-type-with-missing-subclasses) names it.
- An `internal` class that inherits from a subclass that the test project can see, such as `internal record TimedOut : Failed`. There is no warning, because the test gets values of `Failed`.
- A class in another project that inherits from a subclass, such as `RetryableFailed : Failed`.

## `Strategy.For<T>()` call-site diagnostics

CON310, CON311 and CON312 are errors at a call of `Strategy.For<T>()`, or at `[assembly: GenerateStrategy<T>]`. For a `[PropertyTest]` parameter, the same reason is in the warning [CON109](analyzers.md#con109-no-strategy-found-for-propertytest-parameter), because another way to give the parameter a value may follow later.

The message says which part of the type is the reason. To generate the type anyway, write an `IStrategyProvider<T>` with [`[DefaultStrategy]`](attributes.md#defaultstrategy).

### CON310: interface without a strategy

**Severity:** Error

No type in the project of the interface implements it, or the test project can't see those that do.

```csharp
public interface IDiscount;

Strategy<IDiscount> discounts = Strategy.For<IDiscount>();  // CON310
```

### CON311: abstract type without a strategy

**Severity:** Error

No type in the project of the abstract class inherits from it, or the test project can't see those that do.

```csharp
public abstract class Animal { }

Strategy<Animal> animals = Strategy.For<Animal>();  // CON311
```

### CON312: type without a strategy

**Severity:** Error

`T`, or a type that it is made of, can't be generated. For example, it has no public constructor, it is private, or it always contains another one of itself.

```csharp
public class Token
{
    private Token() { }

    public static Token Create(int number) => new();
}

Strategy<Token> tokens = Strategy.For<Token>();  // CON312

// Fix: say how to make one
[DefaultStrategy]
public class Tokens : IStrategyProvider<Token>
{
    public Strategy<Token> Create() => Strategy.Integers<int>().Select(Token.Create);
}

Strategy<Token> tokens = Strategy.For<Token>();
```

### CON313: types that contain each other without `[StrategyMaxDepth]`

**Severity:** Warning

Two or more `[GenerateStrategy]` types contain each other, and none has `[StrategyMaxDepth]`. The values can get very deep.

```csharp
// Warning CON313:
[GenerateStrategy]
public partial record Parent(Child? Child);

[GenerateStrategy]
public partial record Child(Parent? Parent);

// Fix: add [StrategyMaxDepth] to at least one side
[GenerateStrategy]
[StrategyMaxDepth(3)]
public partial record Parent(Child? Child);
```

### CON314: `[DefaultStrategy]` can't be used

**Severity:** Error

The class doesn't implement `IStrategyProvider<T>`, is abstract, generic or private, has no constructor without parameters, or is for a built-in type. The same goes for a second one for the same type in a project.

```csharp
// Error:
[DefaultStrategy]
public class SmallNumbers : IStrategyProvider<int>  // CON314
{
    public Strategy<int> Create() => Strategy.Integers(1, 10);
}
```

### CON315: closed type with missing subclasses

**Severity:** Warning

A test uses a C# 15 [`closed`](#closed-hierarchies) class, alone or inside another type, and the test project can't see one of its subclasses. The test never gets values of that subclass. A `[PropertyTest]` parameter gets this warning too.

<!-- sample: not compiled, closed classes need .NET 11 -->
```csharp
// In your production code:
public closed record Payment;
public record Card(int Number) : Payment;
internal record Voucher(int Code) : Payment;

// In your test project:
Strategy<Payment> payments = Strategy.For<Payment>();  // CON315: leaves out 'Voucher'
```

Make the subclass public, or let the test project see it:

```xml
<ItemGroup>
  <InternalsVisibleTo Include="MyApp.Tests" />
</ItemGroup>
```

That doesn't help for a `private` subclass inside another class. Make it public, or write a provider as below that makes its values in another way, such as with a method of your code.

If the test shouldn't get that subclass, write an `IStrategyProvider<Payment>` with [`[DefaultStrategy]`](attributes.md#defaultstrategy). The warning is only for closed classes, because an ordinary abstract class doesn't promise a complete list.

## See also

- [How to use Strategy.For&lt;T&gt;()](../how-to/use-generate-for.md)
- [How the source generator works](../explanation/generate-for-source-generator.md)
- [Analyzers](analyzers.md), also for CON200 to CON205 and CON300 to CON302
- [Attributes](attributes.md)
