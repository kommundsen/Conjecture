# Strategies reference

All the strategies, and the methods that combine them.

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

- Only the projects of your solution count, not NuGet packages or .NET. Calls through an interface lead to every implementation in the projects that the test uses.
- Constants in the test itself don't count, and neither do texts for exceptions and interpolated strings.
- **Not found:** values from configuration files, calls through reflection, emoji and other characters above U+FFFF in a text, and `DateTimeOffset` constants. Two constants that are needed at the same time are still rarely found.

A seed can give other examples after a constant in your code changes, or after a call to other code is added. [Saved examples](../explanation/example-database.md) don't depend on it. To turn it off:

```csharp
[PropertyTest(UseCodeConstants = false)]
public bool My_property(int value) => ...;
```

## Numeric strategies

### `Strategy.Integers`

```csharp
Strategy<T> Strategy.Integers<T>()
    where T : IBinaryInteger<T>, IMinMaxValue<T>
Strategy<T> Strategy.Integers<T>(T min, T max)
    where T : IBinaryInteger<T>
Strategy<BigInteger> Strategy.Integers(BigInteger min, BigInteger max)
```

Generates any value of an integer type, or one from `min` to `max`. Works with all of them, from `sbyte` to `UInt128`, `nint` and `nuint`.

A `BigInteger` has no largest value, so it always needs limits. A test parameter of this type gets numbers of up to 255 bits, unless [`[StrategyRange]`](generate-for.md#strategyrange) says otherwise.

Shrinks toward zero, or toward the limit that is closest to it.

### `Strategy.Doubles`, `Strategy.Floats` and `Strategy.Halves`

```csharp
Strategy<double> Strategy.Doubles()
Strategy<double> Strategy.Doubles(double min, double max)
Strategy<float> Strategy.Floats()
Strategy<float> Strategy.Floats(float min, float max)
Strategy<Half> Strategy.Halves()
Strategy<Half> Strategy.Halves(Half min, Half max)
```

Without limits, they generate any value, also `NaN` and both infinities. The limits can't be `NaN`.

### `Strategy.Decimals`

```csharp
Strategy<decimal> Strategy.Decimals()
Strategy<decimal> Strategy.Decimals(decimal min, decimal max)
Strategy<decimal> Strategy.Decimals(decimal min, decimal max, int scale)
```

Generates any `decimal`, or one from `min` to `max`. With `scale`, it has at most that many decimal places, such as 2 for amounts of money.

### `Strategy.RoundingModes`

```csharp
Strategy<MidpointRounding> Strategy.RoundingModes()
```

Picks one of the five `MidpointRounding` modes. Shrinks toward `ToEven`, which .NET uses by default.

### `Strategy.Booleans`

```csharp
Strategy<bool> Strategy.Booleans()
```

Generates `true` and `false` equally often.

## String strategies

For `Strings`, `IdentifierStrings`, `NumericStrings`, `VersionStrings` and `Runes`, see [String strategies](string-strategies.md). For `Matching`, `NotMatching` and formats such as `UrlStrings`, see [Regex strategies](regex-strategies.md).

### `Strategy.Chars`

```csharp
Strategy<char> Strategy.Chars()
```

Generates any `char`, also half of an emoji. For whole characters, use `Strategy.Runes()`.

### `Strategy.Guids`

```csharp
Strategy<Guid> Strategy.Guids()
```

Generates a `Guid` from random bytes, so its version is random too.

## Date and time strategies

```csharp
Strategy<DateTime> Strategy.DateTimes()
Strategy<DateTime> Strategy.DateTimes(DateTime min, DateTime max)
Strategy<DateTimeOffset> Strategy.DateTimeOffsets()
Strategy<DateTimeOffset> Strategy.DateTimeOffsets(DateTimeOffset min, DateTimeOffset max)
Strategy<TimeSpan> Strategy.TimeSpans()
Strategy<TimeSpan> Strategy.TimeSpans(TimeSpan min, TimeSpan max)
Strategy<DateOnly> Strategy.DateOnlys()
Strategy<DateOnly> Strategy.DateOnlys(DateOnly min, DateOnly max)
Strategy<TimeOnly> Strategy.TimeOnlys()
Strategy<TimeOnly> Strategy.TimeOnlys(TimeOnly min, TimeOnly max)
```

Each one generates any value of its type, or one from `min` to `max`.

- **`DateTimes`:** Without limits, their `Kind` is `Unspecified`. [`.WithKinds()`](time-strategies.md#withkinds) gives all three kinds.
- **`DateTimeOffsets`:** Without limits, their offset is zero.

For time zones, clocks, and values near midnight or a change to daylight saving time, see [Time strategies](time-strategies.md).

## Globalization strategies

### `Strategy.Cultures`

```csharp
Strategy<CultureInfo> Strategy.Cultures()
Strategy<CultureInfo> Strategy.Cultures(CultureTypes types)
```

Picks one of the cultures of .NET, or one of the given types. Shrinks toward `CultureInfo.InvariantCulture`.

To pick cultures by calendar, see [Culture and calendar strategies](time-strategies.md#culture-and-calendar-strategies).

## Index and Range strategies

```csharp
Strategy<Index> Strategy.Indices(int maxValue = 100)
Strategy<Range> Strategy.Ranges(int maxValue = 100)
```

They generate values that fit an array of length `maxValue`, counted from the start or from the end, such as `1..^2`. They shrink toward `0` and `0..0`.

An `Index` can also point just after the last item, such as `^0`, and `array[index]` then throws. To pick an item, use `Strategy.Integers(0, length - 1)`. A negative `maxValue` throws an `ArgumentOutOfRangeException`.

## Version strategies

```csharp
Strategy<Version> Strategy.Versions(int maxMajor = 9, int maxMinor = 9, int maxBuild = 9, int maxRevision = 9)
```

Generates a `System.Version` with four parts, each from 0 to its maximum. Shrinks toward `0.0.0.0`. A negative maximum throws an `ArgumentOutOfRangeException`.

For text such as `"1.2.3"`, see [`Strategy.VersionStrings()`](string-strategies.md).

## Network strategies

For IP addresses, host names, URIs and email addresses, see [Network strategies](network-strategies.md).

## Collection strategies

### `Strategy.Arrays`

```csharp
Strategy<T[]> Strategy.Arrays<T>(Strategy<T> elements, int minSize = 0, int maxSize = 100)
```

Generates an array with `minSize` to `maxSize` items. For a fixed size, give the same number twice.

### `Strategy.Lists`

```csharp
Strategy<List<T>> Strategy.Lists<T>(Strategy<T> elements, int minSize = 0, int maxSize = 100)
```

Generates a list with `minSize` to `maxSize` items. A list never has more than `minSize` + 100,000 items, because the test would take too long. The [test output](../how-to/see-what-was-tested.md#read-the-summary) says so. The same is true for the other collections, and for the characters of a string.

### `Strategy.Lists` with `distinctBy`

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

### `Strategy.Sets`

```csharp
Strategy<HashSet<T>> Strategy.Sets<T>(Strategy<T> elements, int minSize = 0, int maxSize = 100)
```

Generates a `HashSet<T>` with `minSize` to `maxSize` different items.

### `Strategy.Dictionaries`

```csharp
Strategy<Dictionary<TKey, TValue>> Strategy.Dictionaries<TKey, TValue>(
    Strategy<TKey> keys,
    Strategy<TValue> values,
    int minSize = 0,
    int maxSize = 100)
    where TKey : notnull
```

Generates a dictionary with `minSize` to `maxSize` entries.

## Choice strategies

### `Strategy.Constant`

```csharp
Strategy<T> Strategy.Constant<T>(T value)
```

Always gives `value`. Useful in `OneOf` and `Recursive`.

### `Strategy.OneOf`

```csharp
Strategy<T> Strategy.OneOf<T>(params Strategy<T>[] strategies)
```

Picks one of the strategies for each value, equally often.

### `Strategy.OneOf` with weights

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

### `Strategy.ElementOf`

```csharp
Strategy<T> Strategy.ElementOf<T>(IReadOnlyList<T> values)
```

Picks one of `values`, equally often. The list can't be empty. To pick some more often than others, use [`OneOf` with weights](#strategyoneof-with-weights) and `Constant`.

### `Strategy.Subsets`

```csharp
Strategy<T[]> Strategy.Subsets<T>(IReadOnlyList<T> values, int minSize = 0, int? maxSize = null)
```

Picks some of `values`, each at most once and in the same order as in the list. Every size within the limits is about as likely, and by default that includes none and all of them.

```csharp
Strategy<string[]> roles = Strategy.Subsets(["reader", "writer", "admin"], minSize: 1);
```

A failing example shrinks to the values that it needs. If any values will do, it keeps the first ones.

### `Strategy.DamagedFiles`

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

### `Strategy.Permutations`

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

### `Strategy.ElementOfOrNull`

```csharp
Strategy<T?> Strategy.ElementOfOrNull<T>(IReadOnlyList<T> values)
    where T : class
Strategy<T?> Strategy.ElementOfOrNull<T>(IReadOnlyCollection<T> values)
    where T : struct
```

Picks one element from `values`, and `null` for about 10% of the values. When `values` is empty, it is always `null`.

### `Strategy.Enums`

```csharp
Strategy<T> Strategy.Enums<T>()
    where T : struct, Enum
```

Picks one of the declared values, equally often.

### `.OrNull()`

```csharp
Strategy<int?> numbers = Strategy.Integers<int>().OrNull();
Strategy<string?> names = Strategy.Strings().OrNull();
```

Also generates `null`, for about 10% of the values. Works on strategies of value types and reference types.

## Tuple strategies

```csharp
Strategy<(T1, T2)> Strategy.Tuples<T1, T2>(Strategy<T1> first, Strategy<T2> second)
Strategy<(T1, T2, T3)> Strategy.Tuples<T1, T2, T3>(Strategy<T1> first, Strategy<T2> second, Strategy<T3> third)
Strategy<(T1, T2, T3, T4)> Strategy.Tuples<T1, T2, T3, T4>(Strategy<T1> first, Strategy<T2> second, Strategy<T3> third, Strategy<T4> fourth)
```

Generates a tuple with a value from each strategy.

## Composition strategies

### `Strategy.Compose`

```csharp
Strategy<T> Strategy.Compose<T>(Func<IGenerationContext, T> body)
```

Builds a value in ordinary code. `ctx.Generate(strategy)` gives the next value of a strategy:

```csharp
var strategy = Strategy.Compose<Person>(ctx =>
{
    string name = ctx.Generate(Strategy.Strings(1, 50));
    int age = ctx.Generate(Strategy.Integers<int>(0, 150));
    return new Person(name, age);
});
```

`ctx` has these methods:

- `T Generate<T>(Strategy<T> strategy)` gives a value
- `T Generate<T>(Func<IGenerationContext, T> body)` is short for `Generate(Strategy.Compose(body))`, for an [inner value of a recursive one](../how-to/generate-recursive-structures.md#build-the-value-in-a-method-of-your-own)
- `void Assume(bool condition)` skips the example if the condition is false
- `void Maximize(double observation, string label = "default")`, `void Minimize(...)` move later examples toward larger or smaller numbers, see [How to use targeted testing](../how-to/use-targeted-testing.md)

### `Strategy.Recursive`

```csharp
Strategy<T> Strategy.Recursive<T>(Strategy<T> baseCase, Func<Strategy<T>, Strategy<T>> recursive, int maxDepth = 5)
```

Builds values that contain others of the same type, such as trees. See [How to generate recursive structures](../how-to/generate-recursive-structures.md).

### `Strategy.StateMachineRuns`

```csharp
Strategy<StateMachineRun<TState>> Strategy.StateMachineRuns<TState, TCommand>(IStateMachine<TState, TCommand> machine, int maxSteps = 50)
```

Runs up to `maxSteps` random commands on something that has a state. See [How to test stateful systems](../how-to/test-stateful-systems.md).

### `Strategy.CallChains`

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

When your code needs the counterexample as a value, use `Property.FindCounterexample`. It takes the same assertions, and returns `null` if it found none:

```csharp
Task<Counterexample<T>?> Property.FindCounterexample<T>(Strategy<T> strategy, Action<T> assertion,
    Action<Counterexample<T>>? onFound = null, ConjectureSettings? settings = null, CancellationToken cancellationToken = default)
```

See [How to get the counterexample in code](../how-to/get-the-counterexample-in-code.md).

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

## LINQ methods

You can also write `Select`, `Where` and `SelectMany` as `from ... select` queries.

### `Select`

Changes each value.

```csharp
Strategy<string> upperStrings = Strategy.Strings().Select(s => s.ToUpperInvariant());
```

### `Where`

Leaves out some values. If it leaves out most of them, the test gets slow, see [CON101](analyzers.md#con101-where-that-rejects-most-values).

```csharp
Strategy<int> odds = Strategy.Integers<int>(0, 1000).Where(n => n % 2 != 0);
```

### `SelectMany`

Uses a value to make the next strategy.

```csharp
Strategy<(List<int>, int)> listWithElement =
    Strategy.Lists(Strategy.Integers<int>(), minSize: 1)
        .SelectMany(list =>
            Strategy.ElementOf(list).Select(elem => (list, elem)));
```

### `Zip`

```csharp
Strategy<(T, TSecond)> Zip<T, TSecond>(this Strategy<T> source, Strategy<TSecond> second)
Strategy<TResult> Zip<T, TSecond, TResult>(this Strategy<T> source, Strategy<TSecond> second, Func<T, TSecond, TResult> resultSelector)
```

Generates a pair, with one value from each strategy.

### `WithLabel`

```csharp
Strategy<T> WithLabel<T>(this Strategy<T> source, string label)
    where T : notnull
```

Names the value in the failure message of `Property.ForAll`, which otherwise says `value`. In a `[PropertyTest]`, the message uses the names of the parameters instead.

## Extension methods

For `.Positive()`, `.NonEmpty()`, `|` and similar ones, see [Extension methods](extension-methods.md).
