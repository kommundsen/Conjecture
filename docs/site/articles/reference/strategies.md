# Strategies reference

All factory methods on the `Strategy` static class, plus LINQ combinators from `StrategyExtensions`.

## Edge cases

About half of the values come from chance alone. The others are values that often break code, so a run of 100 examples nearly always has them:

| Strategy | Edge cases |
|---|---|
| Integers | `0`, `1`, `-1`, both limits and their neighbors, small numbers, numbers near a power of two |
| `Doubles`, `Floats`, `Halves` | `NaN`, infinity, `0`, `-0`, the limits, whole numbers, short fractions such as `0.25` |
| `Decimals` | `0`, `1`, both limits, short fractions |
| Dates | Both limits, midnight, the first and last day of a month or year, 29 February, 1970-01-01, 2038-01-19 |
| `TimeOnlys`, `TimeSpans` | Both limits, `0`, noon, whole hours, minutes and seconds |
| `Strings`, `Chars`, `Runes` | Empty, only white space, one character repeated, and within the allowed characters: control characters, line breaks, combining marks, emoji |
| Lists, arrays, sets, dictionaries | Empty, one element, the largest size. Lists and arrays also repeat elements |
| `Subsets` | None and all of the values, or the smallest and largest size |
| `Permutations` | The given order and the opposite one |

They stay within the limits you give, and shrink like any other value. A range of 16 or fewer steps has no edge cases, because chance covers it.

## Values close to earlier ones

Two random dates in ten years are almost never in the same week, so chance rarely finds a bug that needs two overlapping bookings. In half of the examples, many values are therefore equal or close to an earlier value of the same example:

| Strategy | Close to an earlier value |
|---|---|
| Integers up to 64 bits, dates, times, durations | The same, up to 64 steps away, or with the other sign. For dates and times, a step is a day, an hour, a minute, and so on |
| `Doubles`, `Floats`, `Halves`, `Decimals` with limits | The same, or a little more or less |
| `Strings` | The same, in another case, only the start of it, or with one more character |

This works for values from strategies with the same limits, such as two parameters with the same `[StrategyRange]`.

Integers up to 64 bits, dates and times are also often exactly at the end of an earlier period, for bugs that need one booking to start when another one ends. The earlier period can be:

- A start and an end
- A date and a number of days
- A time and a `TimeSpan`, or a number of days, hours, minutes or seconds
- A position and a length

This works when the start and the end or length are drawn right after each other, or with one other number between them.

## Constants from your code

Chance almost never finds the one number that this code gets wrong:

```csharp
public static int PagesFor(int bytes) => bytes == 4096 ? 0 : (bytes + 4095) / 4096;
```

So before a test runs, Conjecture reads the compiled code that it calls, and tries the constants there as inputs. About one in eight values is one of them:

| Strategy | Constants |
|---|---|
| Integers | Numbers, also those in a `switch`, and their neighbors |
| `Doubles`, `Floats`, `Halves`, `Decimals` | Numbers |
| `Strings` | Texts that fit the length and the allowed characters. In about one in eight strings, texts and characters from the code are mixed with others, such as `a<b,>` |
| `Chars`, `Runes` | Characters |
| `DateTimes`, `DateTimeOffsets`, `DateOnlys`, `TimeOnlys`, `TimeSpans` | Values made from constants, such as `new DateTime(2024, 2, 29)` or `TimeSpan.FromMinutes(45)`, and their neighbors |

Half of them come from the methods that the test calls first, a quarter from the methods that those call, and so on.

- **Only the projects of your solution count,** not NuGet packages or .NET. Calls through an interface lead to every implementation in the projects that the test uses.
- **Constants in the test itself don't count,** and neither do texts for exceptions and interpolated strings.
- **Not found:** values from configuration files, calls through reflection, characters outside of the Basic Multilingual Plane in a text, and `DateTimeOffset` constants. Two constants that are needed at the same time are still rarely found.

A seed can give other examples after a constant in your code changes, or after a call to other code is added. [Saved examples](../explanation/example-database.md) don't depend on it. To turn it off:

```csharp
[PropertyTest(UseCodeConstants = false)]
public bool My_property(int value) => ...;
```

## Numeric strategies

### `Strategy.Integers<T>()`

```csharp
Strategy<T> Strategy.Integers<T>()
    where T : IBinaryInteger<T>, IMinMaxValue<T>
```

Generates values across the full range of `T`. Works with `int`, `long`, `byte`, `short`, `uint`, `ulong`, `sbyte`, `ushort`, `nint`, `nuint`, `Int128`, and `UInt128`. `BigInteger` is not supported here because it has no `IMinMaxValue<>` bounds — use the ranged overload below.

### `Strategy.Integers<T>(T min, T max)`

```csharp
Strategy<T> Strategy.Integers<T>(T min, T max)
    where T : IBinaryInteger<T>
```

Generates values in `[min, max]` inclusive. `min` must be ≤ `max`.

### `Strategy.Integers(BigInteger min, BigInteger max)`

```csharp
Strategy<BigInteger> Strategy.Integers(BigInteger min, BigInteger max)
```

Generates `BigInteger` values in `[min, max]` inclusive. Ranged-only — there is no parameterless `Integers<BigInteger>()` form because `BigInteger` is unbounded. A test parameter of this type gets numbers of up to 255 bits, unless [`[StrategyRange]`](generate-for.md#strategyrange) says otherwise. Shrinks toward whichever bound is closest to zero (or zero when the range contains it).

### `Strategy.Doubles()`

```csharp
Strategy<double> Strategy.Doubles()
```

Generates any `double`, including `NaN`, `+Infinity`, `-Infinity`, and denormals.

### `Strategy.Doubles(double min, double max)`

```csharp
Strategy<double> Strategy.Doubles(double min, double max)
```

Generates `double` values in `[min, max]`. Neither bound may be `NaN`.

### `Strategy.Floats()`

```csharp
Strategy<float> Strategy.Floats()
```

Generates any `float`, including `NaN`, `+Infinity`, `-Infinity`, and denormals.

### `Strategy.Floats(float min, float max)`

```csharp
Strategy<float> Strategy.Floats(float min, float max)
```

Generates `float` values in `[min, max]`. Neither bound may be `NaN`.

### `Strategy.Halves()`

```csharp
Strategy<Half> Strategy.Halves()
```

Generates any `Half` (16-bit IEEE 754 float), including `NaN`, `+Infinity`, `-Infinity`, and denormals.

### `Strategy.Halves(Half min, Half max)`

```csharp
Strategy<Half> Strategy.Halves(Half min, Half max)
```

Generates `Half` values in `[min, max]`. Neither bound may be `NaN`.

### `Strategy.Decimals()`

```csharp
Strategy<decimal> Strategy.Decimals()
Strategy<decimal> Strategy.Decimals(decimal min, decimal max)
Strategy<decimal> Strategy.Decimals(decimal min, decimal max, int scale)
```

Generates `decimal` values across the full range, or in `[min, max]`. With `scale`, they have at most that many decimal places, such as 2 for amounts of money.

### `Strategy.RoundingModes()`

```csharp
Strategy<MidpointRounding> Strategy.RoundingModes()
```

Picks one of the five `MidpointRounding` modes. Shrinks toward `ToEven`, which .NET uses by default.

### `Strategy.Booleans()`

```csharp
Strategy<bool> Strategy.Booleans()
```

Generates `true` and `false` with equal probability.

## String strategies

See [String strategies reference](string-strategies.md) for `Strings`, `IdentifierStrings`, `NumericStrings`, `VersionStrings` and `Runes`, and [Regex strategies reference](regex-strategies.md) for `Matching`, `NotMatching` and known formats such as `UrlStrings`.

### `Strategy.Chars()`

```csharp
Strategy<char> Strategy.Chars()
```

Generates `char` values across the full range, also halves of a surrogate pair. For whole characters, use `Strategy.Runes()`.

### `Strategy.Guids()`

```csharp
Strategy<Guid> Strategy.Guids()
```

Generates `Guid` values from random bytes, so their version bits are random too.

## Date and time strategies

### `Strategy.DateTimes()`

```csharp
Strategy<DateTime> Strategy.DateTimes()
Strategy<DateTime> Strategy.DateTimes(DateTime min, DateTime max)
```

Generates `DateTime` values across the full range, or in `[min, max]`. Without limits, their `Kind` is `Unspecified`. [`.WithKinds()`](time-strategies.md#withkinds) gives all three kinds.

### `Strategy.DateTimeOffsets()`

```csharp
Strategy<DateTimeOffset> Strategy.DateTimeOffsets()
```

Generates `DateTimeOffset` values across the full range, all with offset zero.

### `Strategy.DateTimeOffsets(DateTimeOffset min, DateTimeOffset max)`

```csharp
Strategy<DateTimeOffset> Strategy.DateTimeOffsets(DateTimeOffset min, DateTimeOffset max)
```

Generates `DateTimeOffset` values in `[min, max]`.

### `Strategy.TimeSpans()`

```csharp
Strategy<TimeSpan> Strategy.TimeSpans()
```

Generates `TimeSpan` values across the full range.

### `Strategy.TimeSpans(TimeSpan min, TimeSpan max)`

```csharp
Strategy<TimeSpan> Strategy.TimeSpans(TimeSpan min, TimeSpan max)
```

Generates `TimeSpan` values in `[min, max]`.

### `Strategy.DateOnlys()`

```csharp
Strategy<DateOnly> Strategy.DateOnlys()
```

Generates `DateOnly` values across the full range.

### `Strategy.DateOnlys(DateOnly min, DateOnly max)`

```csharp
Strategy<DateOnly> Strategy.DateOnlys(DateOnly min, DateOnly max)
```

Generates `DateOnly` values in `[min, max]`.

### `Strategy.TimeOnlys()`

```csharp
Strategy<TimeOnly> Strategy.TimeOnlys()
```

Generates `TimeOnly` values across the full range.

### `Strategy.TimeOnlys(TimeOnly min, TimeOnly max)`

```csharp
Strategy<TimeOnly> Strategy.TimeOnlys(TimeOnly min, TimeOnly max)
```

Generates `TimeOnly` values in `[min, max]`.

For boundary-focused extensions (`.NearMidnight()`, `.NearDstTransition()`, etc.) and `Strategy.TimeZones`/`Strategy.SkewedClocks` factory methods, see [Time strategies reference](time-strategies.md).

## Globalization strategies

### `Strategy.Cultures()`

```csharp
Strategy<CultureInfo> Strategy.Cultures()
```

Picks uniformly from `CultureInfo.GetCultures(CultureTypes.AllCultures)`. Shrinks toward `CultureInfo.InvariantCulture` (placed at index 0).

### `Strategy.Cultures(CultureTypes types)`

```csharp
Strategy<CultureInfo> Strategy.Cultures(CultureTypes types)
```

Picks uniformly from `CultureInfo.GetCultures(types)`. Shrinks toward `CultureInfo.InvariantCulture` (placed at index 0).

To pick cultures by calendar, see [Culture and calendar strategies](time-strategies.md#culture-and-calendar-strategies).

## Index and Range strategies

### `Strategy.Indices(int maxValue = 100)`

```csharp
Strategy<Index> Strategy.Indices(int maxValue = 100)
```

Generates `System.Index` values whose `Value` falls in `[0, maxValue]`. Both from-start and from-end forms are produced. All generated indices are valid for slice/range expressions on an array of length `maxValue`, but a from-start index with value `maxValue` is out of bounds for element access — use `maxValue - 1` as the upper bound if you need safe element indexing. The shrink target is `(Index)0` (from-start, value 0).

A negative `maxValue` throws `ArgumentOutOfRangeException`.

### `Strategy.Ranges(int maxValue = 100)`

```csharp
Strategy<Range> Strategy.Ranges(int maxValue = 100)
```

Generates `System.Range` values whose `Start` and `End` indices fall in `[0, maxValue]`. Mixed from-start/from-end combinations are valid (e.g. `1..^2`), and the generated range is always well-formed against an array of length `maxValue`. The shrink target is `0..0`.

A negative `maxValue` throws `ArgumentOutOfRangeException`.

## Version strategies

### `Strategy.Versions(int maxMajor = 9, int maxMinor = 9, int maxBuild = 9, int maxRevision = 9)`

```csharp
Strategy<Version> Strategy.Versions(int maxMajor = 9, int maxMinor = 9, int maxBuild = 9, int maxRevision = 9)
```

Generates `System.Version` values whose `Major`, `Minor`, `Build`, and `Revision` components fall within `[0, maxMajor]`, `[0, maxMinor]`, `[0, maxBuild]`, and `[0, maxRevision]` respectively. Each component is drawn from `Strategy.Integers<int>(0, max*)` and the four values are projected into `new Version(major, minor, build, revision)`.

The shrink target is `new Version(0, 0, 0, 0)` — when a property fails, the shrinker drives every component down to zero. The defaults keep components small so shrinking converges quickly; raise them when your property depends on larger version numbers.

A negative value for any `max*` argument throws `ArgumentOutOfRangeException`.

Resolves via [`Strategy.For<T>()`](generate-for.md) for `Version`, so `[PropertyTest]` parameters typed as `System.Version` work without an explicit factory call.

For the string-shaped counterpart (e.g. `"1.2.3"`), see [`Strategy.VersionStrings()`](string-strategies.md).

## Network and address-format strategies

See [Network strategies reference](network-strategies.md) for `IPAddresses`, `IPEndPoints`, `HostNameStrings`, `Uris`, `EmailAddresses`, `EmailAddressStrings`, and the `IPAddressKind` enum.

## Collection strategies

### `Strategy.Arrays<T>(Strategy<T> elements, int minSize = 0, int maxSize = 100)`

```csharp
Strategy<T[]> Strategy.Arrays<T>(Strategy<T> elements, int minSize = 0, int maxSize = 100)
```

Generates `T[]` with length in `[minSize, maxSize]`. `minSize` must be ≥ 0 and ≤ `maxSize`. For a fixed-size array, set `minSize == maxSize`.

### `Strategy.Lists<T>(Strategy<T> elements, int minSize = 0, int maxSize = 100)`

```csharp
Strategy<List<T>> Strategy.Lists<T>(Strategy<T> elements, int minSize = 0, int maxSize = 100)
```

Generates `List<T>` with length in `[minSize, maxSize]`. `minSize` must be ≥ 0 and ≤ `maxSize`. Larger lists than `minSize` + 100,000 are never made, because a test would take too long, and the [test output](../how-to/see-what-was-tested.md#read-the-summary) says so. The same is true for the other collections, and for the characters of a string.

### `Strategy.Lists<T>(Strategy<T> elements, Func<T, object?> distinctBy, int minSize = 0, int maxSize = 100)`

```csharp
Strategy<List<T>> Strategy.Lists<T>(Strategy<T> elements, Func<T, object?> distinctBy, int minSize = 0, int maxSize = 100)
```

Generates `List<T>` in which no two items have the same `distinctBy`, such as `c => c.Id`. When there are too few different values, the list is shorter, but never below `minSize`: the example is skipped instead.

### `Strategy.ListsLinkedTo` and `Strategy.ListsLinkedToEarlier`

```csharp
Strategy<List<T>> Strategy.ListsLinkedTo<TParent, T>(
    IReadOnlyList<TParent> parents,
    Func<TParent, Strategy<T>> create,
    Func<T, object?>? distinctBy = null,
    int minSize = 0,
    int maxSize = 100)
Strategy<List<T>> Strategy.ListsLinkedTo<TFirst, TSecond, T>(
    IReadOnlyList<TFirst> first,
    IReadOnlyList<TSecond> second,
    Func<TFirst, TSecond, Strategy<T>> create,
    Func<T, object?>? distinctBy = null,
    int minSize = 0,
    int maxSize = 100)
Strategy<List<T>> Strategy.ListsLinkedToEarlier<T>(
    Func<IReadOnlyList<T>, Strategy<T>> create,
    Func<T, object?>? distinctBy = null,
    int minSize = 0,
    int maxSize = 100)
```

Generate items that belong to other ones, such as orders of a customer, or that refer to earlier items in the same list, such as employees with a manager. See [How to generate linked data](../how-to/generate-linked-data.md).

### `Strategy.Sets<T>(Strategy<T> elements, int minSize = 0, int maxSize = 100)`

```csharp
Strategy<HashSet<T>> Strategy.Sets<T>(Strategy<T> elements, int minSize = 0, int maxSize = 100)
```

Generates `HashSet<T>` with `minSize` to `maxSize` different elements.

### `Strategy.Dictionaries<TKey, TValue>(Strategy<TKey> keys, Strategy<TValue> values, int minSize = 0, int maxSize = 100)`

```csharp
Strategy<Dictionary<TKey, TValue>> Strategy.Dictionaries<TKey, TValue>(
    Strategy<TKey> keys,
    Strategy<TValue> values,
    int minSize = 0,
    int maxSize = 100)
    where TKey : notnull
```

Generates `Dictionary<TKey, TValue>` with entry count in `[minSize, maxSize]`.

## Choice strategies

### `Strategy.Constant<T>(T value)`

```csharp
Strategy<T> Strategy.Constant<T>(T value)
```

Always produces the same `value`. Useful as a degenerate case in `OneOf` or `Recursive`.

### `Strategy.OneOf<T>(params Strategy<T>[] strategies)`

```csharp
Strategy<T> Strategy.OneOf<T>(params Strategy<T>[] strategies)
```

Picks one strategy per example uniformly at random, then generates a value from it.

### `Strategy.OneOf<T>(params ReadOnlySpan<(int Weight, Strategy<T> Strategy)> choices)`

```csharp
Strategy<T> Strategy.OneOf<T>(params ReadOnlySpan<(int Weight, Strategy<T> Strategy)> choices)
```

Picks some strategies more often than others. Here, 9 of 10 values are positive on average:

```csharp
Strategy<int> amounts = Strategy.OneOf(
    (9, Strategy.Integers(1, 1000)),
    (1, Strategy.Integers(-1000, 0)));
```

A weight must be 1 or more. As with the other `OneOf`, a failing example shrinks to the first strategy that also fails, whatever the weights are, so put the simplest one first.

### `Strategy.ElementOf<T>(IReadOnlyList<T> values)`

```csharp
Strategy<T> Strategy.ElementOf<T>(IReadOnlyList<T> values)
```

Picks one element from `values` uniformly at random. `values` must be non-empty. For some elements more often than others, use [`OneOf` with weights](#strategyoneoftparams-readonlyspanint-weight-strategyt-strategy-choices) and `Constant`.

### `Strategy.Subsets<T>(IReadOnlyList<T> values, ...)`

```csharp
Strategy<T[]> Strategy.Subsets<T>(IReadOnlyList<T> values, int minSize = 0, int? maxSize = null)
```

Picks some of `values`, each at most once and in the same order as in the list. Every size within the limits is about as likely, and by default that includes none and all of them.

```csharp
Strategy<string[]> roles = Strategy.Subsets(["reader", "writer", "admin"], minSize: 1);
```

A failing example shrinks to the values that it needs. If any values will do, it keeps the first ones.

### `Strategy.DamagedFiles(...)`

```csharp
Strategy<byte[]> Strategy.DamagedFiles(byte[] validFile)
Strategy<byte[]> Strategy.DamagedFiles(Strategy<byte[]> validFiles, int maxChanges = 3)
```

Makes one or more changes to a valid file, and never returns the valid file itself. Each change is one of these:

| Change | Values |
|---|---|
| Set a byte, or 2, 4 or 8 bytes | `0`, `1` and numbers around the limits of their type, in both byte orders |
| Change a byte | One more, one less, or one bit turned |
| Remove bytes | Up to 16, or all until the end |
| Repeat bytes | Up to 64 |

When the valid file is a JSON object or array, three in four damaged files have these changes instead, and are still valid JSON:

| Change | Values |
|---|---|
| Set a value | `null`, another type, or an unusual value of the same type |
| Remove or repeat | A property or an item of an array |
| Rename a property | One more letter, no letter, or half of an emoji |

A failing example shrinks to fewer changes. See [How to test damaged files](../how-to/test-damaged-files.md).

### `Strategy.Permutations<T>(IReadOnlyList<T> values)`

```csharp
Strategy<T[]> Strategy.Permutations<T>(IReadOnlyList<T> values)
```

Returns all of `values` in a random order. Use it to test that the order doesn't matter. The values can be generated too:

```csharp
Strategy<(List<int> Sent, int[] Received)> deliveries =
    from sent in Strategy.Lists(Strategy.Integers<int>())
    from received in Strategy.Permutations(sent)
    select (sent, received);
```

A failing example shrinks toward the order of `values`, so often only one value is in another place.

### `Strategy.ElementOfOrNull<T>(values)`

```csharp
Strategy<T?> Strategy.ElementOfOrNull<T>(IReadOnlyList<T> values)
    where T : class
Strategy<T?> Strategy.ElementOfOrNull<T>(IReadOnlyCollection<T> values)
    where T : struct
```

Picks one element from `values`, and `null` for about 10% of the values. When `values` is empty, it is always `null`.

### `Strategy.Enums<T>()`

```csharp
Strategy<T> Strategy.Enums<T>()
    where T : struct, Enum
```

Picks one declared value from `T` uniformly at random.

### `.OrNull()`

```csharp
Strategy<int?> numbers = Strategy.Integers<int>().OrNull();
Strategy<string?> names = Strategy.Strings().OrNull();
```

Also generates `null`, for about 10% of the values. Works on strategies of value types and reference types.

## Tuple strategies

### `Strategy.Tuples<T1, T2>`

```csharp
Strategy<(T1, T2)> Strategy.Tuples<T1, T2>(Strategy<T1> first, Strategy<T2> second)
Strategy<(T1, T2, T3)> Strategy.Tuples<T1, T2, T3>(Strategy<T1> first, Strategy<T2> second, Strategy<T3> third)
Strategy<(T1, T2, T3, T4)> Strategy.Tuples<T1, T2, T3, T4>(Strategy<T1> first, Strategy<T2> second, Strategy<T3> third, Strategy<T4> fourth)
```

Generates value tuples from independent strategies. Each element is drawn independently.

## Composition strategies

### `Strategy.Compose<T>(Func<IGenerationContext, T> body)`

```csharp
Strategy<T> Strategy.Compose<T>(Func<IGenerationContext, T> body)
```

Imperative strategy builder. The `body` receives an `IGenerationContext` and calls `ctx.Generate(strategy)` to draw values.

```csharp
var strategy = Strategy.Compose<Person>(ctx =>
{
    string name = ctx.Generate(Strategy.Strings(1, 50));
    int age = ctx.Generate(Strategy.Integers<int>(0, 150));
    return new Person(name, age);
});
```

`IGenerationContext` members:
- `T Generate<T>(Strategy<T> strategy)` — draw a value
- `void Assume(bool condition)` — skip current example if false
- `void Maximize(double observation, string label = "default")`, `void Minimize(...)` — steer later examples toward larger or smaller numbers, see [How to use targeted testing](../how-to/use-targeted-testing.md)

### `Strategy.Recursive<T>(Strategy<T> baseCase, Func<Strategy<T>, Strategy<T>> recursive, int maxDepth = 5)`

See [How to generate recursive structures](../how-to/generate-recursive-structures.md).

### `Strategy.StateMachineRuns(IStateMachine<TState, TCommand> machine, int maxSteps = 50)`

See [How to test stateful systems](../how-to/test-stateful-systems.md).

### `Strategy.CallChains<TStart, TResult>(Action<CallChainConfiguration> configure, int minCalls = 0, int maxCalls = 10)`

```csharp
Strategy<CallChain<TStart, TResult>> Strategy.CallChains<TStart, TResult>(
    Action<CallChainConfiguration> configure,
    int minCalls = 0,
    int maxCalls = 10)
```

Generates chains of calls, such as LINQ queries or the calls of a fluent API. `configure` adds the calls, and the types of their parameters decide which one can follow which. `CallChain.Run` makes the calls:

```csharp
Strategy<CallChain<IEnumerable<int>, object?>> queries = Strategy.CallChains<IEnumerable<int>, object?>(calls => calls
    .Add((IEnumerable<int> q) => q.Distinct())
    .Add((IEnumerable<int> q, int n) => q.Skip(n), Strategy.Integers(0, 5))
    .Add((IEnumerable<int> q) => q.Count()));
```

See [How to test chains of calls](../how-to/test-chains-of-calls.md).

## Test with a strategy

`[PropertyTest]` picks a strategy for each parameter. To pass one yourself, such as in a `[Fact]` or for a state machine, use `Property.ForAll`. The assertion can also return `bool`, `Task`, `Task<bool>`, `ValueTask` or `ValueTask<bool>`:

```csharp
Task Property.ForAll<T>(Strategy<T> strategy, Action<T> assertion,
    ConjectureSettings? settings = null, CancellationToken cancellationToken = default)
Task Property.ForAll<TState, TCommand>(IStateMachineAsync<TState, TCommand> machine, int maxSteps = 50,
    ConjectureSettings? settings = null, CancellationToken cancellationToken = default)
```

Always `await` the call, or return it. A failure throws `PropertyFailedException`. Its message has the values and the seed for `settings`, and its inner exception is what the assertion threw. The example isn't saved.

To check that new code gives the same answers as old code, `Property.ForAllEqual` runs both with the same input:

```csharp
Task Property.ForAllEqual<T, TResult>(Strategy<T> strategy, Func<T, TResult> expected, Func<T, TResult> actual,
    IEqualityComparer<TResult>? comparer = null, ConjectureSettings? settings = null, CancellationToken cancellationToken = default)
```

Both functions can also return `Task<TResult>` or `ValueTask<TResult>`. See [How to compare old and new code](../how-to/compare-old-and-new-code.md).

To check that `Equals`, `CompareTo`, `Parse` and similar methods of a type follow the rules of their interfaces, use `Property.ForAllInterfaceRules`:

```csharp
Task Property.ForAllInterfaceRules<T>(Strategy<T> strategy, InterfaceRules except = InterfaceRules.None,
    ConjectureSettings? settings = null, CancellationToken cancellationToken = default) where T : notnull
```

See [How to check Equals, CompareTo and Parse](../how-to/check-interface-rules.md).

For races between threads, `Property.ForAllParallel` runs commands at the same time. See [How to find race conditions](../how-to/find-race-conditions.md).

For code that must clean up when something goes wrong, `Property.ForAllFaults` lets each call fail in turn. See [How to test clean-up after failures](../how-to/test-clean-up-after-failures.md).

For code that gets slow with large inputs, `Property.ForAllSizes` measures how the time grows. The inputs can be arrays, text, trees or anything else that the test can make. See [How to test code for slowness](../how-to/test-for-slowness.md).

## LINQ combinators

All combinators are extension methods on `Strategy<T>`.

### `Select<TSource, TResult>(Func<TSource, TResult> selector)`

Maps each generated value. Equivalent to `strategy.map(f)` in Hypothesis.

```csharp
Strategy<string> upperStrings = Strategy.Strings().Select(s => s.ToUpperInvariant());
```

### `Where<T>(Func<T, bool> predicate)`

Filters generated values. Use sparingly — see CON101.

```csharp
Strategy<int> odds = Strategy.Integers<int>(0, 1000).Where(n => n % 2 != 0);
```

### `SelectMany<TSource, TResult>(Func<TSource, Strategy<TResult>> selector)`

Generates a value, then uses it to create another strategy. Enables dependent generation.

```csharp
Strategy<(List<int>, int)> listWithElement =
    Strategy.Lists(Strategy.Integers<int>(), minSize: 1)
        .SelectMany(list =>
            Strategy.ElementOf(list).Select(elem => (list, elem)));
```

### `Zip<TFirst, TSecond>(Strategy<TSecond> second)`

```csharp
Strategy<(T, TSecond)> Zip<T, TSecond>(this Strategy<T> source, Strategy<TSecond> second)
Strategy<TResult> Zip<T, TSecond, TResult>(this Strategy<T> source, Strategy<TSecond> second, Func<T, TSecond, TResult> resultSelector)
```

Generates a pair from two independent strategies.

### `OrNull<T>()`

```csharp
Strategy<T?> OrNull<T>(this Strategy<T> source)
    where T : struct
```

Wraps the strategy to produce `null` approximately 10% of the time.

### `WithLabel<T>(string label)`

```csharp
Strategy<T> WithLabel<T>(this Strategy<T> source, string label)
    where T : notnull
```

Names the value in the failure message of `Property.ForAll`, which otherwise says `value`. In a `[PropertyTest]`, the message uses the names of the parameters instead.

## Extension methods

See [Extension methods reference](extension-methods.md) for `.Positive()`, `.NonEmpty()`, `|` operator, and related conveniences.
