# Analyzers reference

The analyzers warn about common mistakes while you write a test. They are in `Conjecture.Core`, so there is nothing to install.

## Rules

### CON101: `Where` that rejects most values

**Severity:** Warning  
**Target:** `.Where()` with a comparison to a constant, such as `n % 1_000 == 0`, or with one that is always `false`.

A filter that rejects most values makes the test slow, and Conjecture may stop it. The analyzer doesn't look into methods, so `.Where(IsPrime)` gets no warning. Filters that keep about half of the values, such as `n % 2 == 0`, get none either. The analyzer can't tell how many values are equal to the constant in other cases. If many are, [suppress the warning](#suppressing-diagnostics).

```csharp
// Triggers CON101:
var thousands = Strategy.Integers<int>(0, 1_000_000).Where(n => n % 1_000 == 0);

// Better: make such values
var thousands = Strategy.Integers<int>(0, 1_000).Select(n => n * 1_000);
```

### CON102: Waiting for a task without `await`

**Severity:** Info  
**Target:** `.Result`, `.GetAwaiter().GetResult()`, or `.Wait()` inside a `[PropertyTest]` method.

Make the method `async` instead.

```csharp
// Triggers CON102:
[PropertyTest]
public bool Bad(int id)
{
    var result = _client.GetAsync($"/api/{id}").Result;  // CON102
    return result.IsSuccessStatusCode;
}

// Better:
[PropertyTest]
public async Task<bool> Good(int id)
{
    var result = await _client.GetAsync($"/api/{id}");
    return result.IsSuccessStatusCode;
}
```

### CON103: Minimum above maximum

**Severity:** Error  
**Target:** Calls of a strategy method where the minimum is above the maximum.

```csharp
// Triggers CON103:
Strategy.Integers<int>(100, 0); // min (100) > max (0)

// Fix:
Strategy.Integers<int>(0, 100);
```

### CON104: `Property.Assume(false)` always skips

**Severity:** Warning  
**Target:** `Property.Assume(false)` without a condition.

It skips every example, so the test checks nothing.

```csharp
// Triggers CON104:
Property.Assume(false);  // test is useless
```

### CON107: Clock or random value in `[PropertyTest]`

**Severity:** Warning  
**Target:** Calls to `Guid.NewGuid()`, `DateTime.Now`, `DateTime.UtcNow`, `DateTimeOffset.Now`, `DateTimeOffset.UtcNow`, `Random.Shared`, `new Random()`, `Environment.TickCount`, or `Environment.TickCount64` inside a `[PropertyTest]` method.

These values are different each time, so a failure can't be repeated or shrunk.

```csharp
// Triggers CON107:
[PropertyTest]
public bool Bad(int x)
{
    Guid id = Guid.NewGuid();  // CON107
    return id != Guid.Empty;
}

// Better: use a parameter
[PropertyTest]
public bool Good([From<GuidStrategy>] Guid id) => id != Guid.Empty;
```

### CON108: `Property.Assume` that is always true

**Severity:** Warning  
**Target:** `Property.Assume(condition)` where the condition is always true because of the parameter's provider. The analyzer goes by the provider's name, so it knows only your own providers named `PositiveInts`, `NegativeInts` or `NonNegativeInts`.

```csharp
// Triggers CON108:
[PropertyTest]
public bool Bad([From<PositiveInts>] int x)
{
    Property.Assume(x > 0);  // CON108: always true for PositiveInts
    return x * 2 > x;
}

// Fix: remove it
[PropertyTest]
public bool Good([From<PositiveInts>] int x) => x * 2 > x;
```

### CON109: No strategy found for `[PropertyTest]` parameter

**Severity:** Warning  
**Target:** `[PropertyTest]` method parameters whose type has [no strategy](generate-for.md#supported-types), without `[From<T>]` or `[FromMethod]`. The message says why.

```csharp
// Triggers CON109:
[PropertyTest]
public bool Bad(MyCustomType x) => x is not null;  // CON109

// Fix: use [From<T>], or add [DefaultStrategy] to the provider
[PropertyTest]
public bool Good([From<MyCustomTypeStrategy>] MyCustomType x) => x is not null;
```

### CON110: Async `[PropertyTest]` without `await`

**Severity:** Info  
**Target:** `async` `[PropertyTest]` methods without an `await`.

```csharp
// Triggers CON110:
[PropertyTest]
public async Task<bool> Bad(int x) { return x > 0; }  // CON110

// Fix: remove async or add an awaited call
[PropertyTest]
public bool Good(int x) => x > 0;
```

### CON111: `Property.Maximize`/`Minimize` outside `[PropertyTest]`

**Severity:** Warning  
**Target:** Calls to `Property.Maximize(…)` or `Property.Minimize(…)` in a method without `[PropertyTest]`. Outside of a property they throw an `InvalidOperationException`.

```csharp
// Triggers CON111:
public void Helper(double x)
{
    Property.Maximize(x);  // CON111
}

// Fix: move the call into a [PropertyTest] method
[PropertyTest]
public bool Good(double x)
{
    Property.Maximize(x);
    return x < 1000;
}
```

### CON112: `Property.ForAll` is not awaited

**Severity:** Error  
**Target:** Calls to `Property.ForAll`, `Property.ForAllEqual`, `Property.ForAllInterfaceRules`, `Property.ForAllParallel`, `Property.ForAllSizes`, `Property.ForAllFaults` and `Property.FindCounterexample` whose task is dropped. Also `faults.Run` with an async function, inside of `Property.ForAllFaults`, and there also when the task goes to a discard or to a variable that nothing reads.

`Property.ForAll` reports a failure through the task it returns. Without `await`, the test passes even if the property is false.

```csharp
// Triggers CON112:
[Fact]
public void Bad()
{
    Property.ForAll(Strategy.Integers<int>(), x => x > 0);  // CON112
}

// Fix:
[Fact]
public async Task Good()
{
    await Property.ForAll(Strategy.Integers<int>(), x => x > 0);
}
```

### CON113: There is a method for this filter

**Severity:** Info  
**Target:** `.Where()` that does the same as one of these methods: `.Positive()`, `.Negative()`, `.NonZero()`, `.NonEmpty()`.

A code fix changes it. This rule was called CJ0050 before 0.33.0.

```csharp
// Triggers CON113:
var pos = Strategy.Integers<int>().Where(x => x > 0);  // CON113

// Fix:
var pos = Strategy.Integers<int>().Positive();
```

### CON114: MSTest can't run this property

**Severity:** Error  
**Target:** MSTest `[PropertyTest]` methods that return something other than `void`, `Task` or `ValueTask`, are `async void`, are `static`, or aren't `public`.

MSTest refuses such a method, and then runs none of the tests in the project.

<!-- sample: MSTest -->
```csharp
// Triggers CON114:
[PropertyTest]
public bool Bad(int x) => x + 0 == x;  // CON114

// Fix: use an assertion
[PropertyTest]
public void Good(int x) => Assert.AreEqual(x, x + 0);
```

### CON115: Parameter has no strategy of its type

**Severity:** Error  
**Target:** `[From<T>]` and `[FromMethod]` that can't give a value for the parameter, because the strategy has another type, or the method doesn't exist, isn't static or has parameters. Also a parameter or property with two attributes that choose its values, such as `[StrategyRegex]` and `[StrategyStringLength]`.

```csharp
// Triggers CON115:
[PropertyTest]
public void Bad([FromMethod(nameof(Ages))] string age) { }  // CON115

private static Strategy<int> Ages() => Strategy.Integers<int>(0, 120);
```

### CON116: `[Example]` doesn't fit the parameters

**Severity:** Error  
**Target:** `[Example]` with too few or too many arguments, or with one that [can't be converted](attributes.md#example) to the type of the parameter. Also [`[ExamplesFromMethod]`](attributes.md#examplesfrommethod) with a method that doesn't exist, isn't static, has parameters, or returns other types than the property takes.

```csharp
// Triggers CON116:
[PropertyTest]
[Example(1)]  // CON116
public void Bad(int x, int y) { }

[PropertyTest]
[Example("2026-02-30")]  // CON116: February has no day 30
public void Bad(DateOnly day) { }

[PropertyTest]
[ExamplesFromMethod(nameof(Ages))]  // CON116: Ages gives int, not string
public void Bad(string age) { }

private static IEnumerable<int> Ages() => [0, 120];
```

The rule checks numbers, dates, times and Guids, also when they are text. Some mistakes are only found when the test runs, such as text for another type, or a time for a `DateOnly`.

### CON117: `[StrategyRange]` doesn't fit the type

**Severity:** Error  
**Target:** `[StrategyRange]` with a limit that the type doesn't have, a minimum above the maximum, numbers for a date or time, or on a type that has no ranges.

```csharp
// Triggers CON117:
[PropertyTest]
public void Bad([StrategyRange(0, 300)] byte x) { }  // CON117: byte goes from 0 to 255

[PropertyTest]
public void Bad([StrategyRange(0.5, 1.5)] int x) { }  // CON117: int has only whole numbers

[PropertyTest]
public void Bad([StrategyRange("2026-02-01", "2026-02-30")] DateOnly x) { }  // CON117: February has no day 30
```

Dates in the wrong order are only found when the test runs.

### CON118: `Sample()` or `Stream()` inside a property

**Severity:** Warning  
**Target:** `Sample()` and `Stream()` on a strategy, in code that Conjecture runs for each example:

- a `[PropertyTest]` method
- a function passed to `Property.ForAll`, `Property.ForAllEqual`, `Property.ForAllParallel`, `Property.ForAllFaults` or `Property.FindCounterexample`
- a function that builds a strategy, such as the one passed to `Strategy.Compose` or `Select`
- the methods of a state machine

These methods pick their own random values, which Conjecture doesn't know about: a seed doesn't repeat them, and a failure doesn't get smaller.

```csharp
// Triggers CON118:
[PropertyTest]
public void Bad()
{
    var age = Strategy.Integers<int>(0, 120).Sample();  // CON118
    Assert.True(Person.IsValidAge(age));
}

// Fix: use a parameter
[PropertyTest]
public void Good([FromMethod(nameof(Ages))] int age)
{
    Assert.True(Person.IsValidAge(age));
}

private static Strategy<int> Ages() => Strategy.Integers<int>(0, 120);
```

A code fix does this for `var x = strategy.Sample();` directly in a `[PropertyTest]` method, if the strategy doesn't use other values of the test.

When a value depends on another one, build both in one strategy:

```csharp
// Triggers CON118:
await Property.ForAll(Strategy.Integers<int>(1, 100), size =>
{
    var index = Strategy.Integers<int>(0, size - 1).Sample();  // CON118
    Assert.InRange(index, 0, size - 1);
});

// Fix:
var positions = Strategy.Compose(ctx =>
{
    var size = ctx.Generate(Strategy.Integers<int>(1, 100));
    return (size, index: ctx.Generate(Strategy.Integers<int>(0, size - 1)));
});
await Property.ForAll(positions, position => Assert.InRange(position.index, 0, position.size - 1));
```

A strategy with a seed, such as `strategy.WithSeed(1).Sample()`, gives the same values each time and gets no warning. The analyzer doesn't look into other methods that a property calls.

### CON120: `[StrategySize]` or `[StrategyStringLength]` can't work

**Severity:** Error  
**Target:** `[StrategySize]` on something that isn't an array, list, set or dictionary, `[StrategyStringLength]` on something that isn't a string, and either of them with a minimum below 0 or above the maximum.

```csharp
// Triggers CON120:
[PropertyTest]
public void Bad([StrategySize(5, 1)] List<int> x) { }  // CON120: minimum of 5, but a maximum of 1

[PropertyTest]
public void Bad([StrategySize(1, 5)] int x) { }  // CON120: an int has no size

// Fix:
[PropertyTest]
public void Good([StrategySize(1, 5)] List<int> x) { }
```

### CON121: Inner value without a strategy of its own

**Severity:** Warning  
**Target:** A method that passes its `IGenerationContext` parameter on to itself, and a method that runs again in a class that keeps the context. A method that takes a value of the type that it returns, other than a built-in one such as `int`, isn't one: it [changes that value](../how-to/test-with-almost-valid-values.md#change-one-part) instead of making one. A call of itself isn't reported when the method doesn't use the result, or only returns it after passing on the same arguments, to draw again.

The test runs, but Conjecture sees the whole result as one value. A failure then can't [shrink to a part of it](../explanation/shrinking.md#what-values-shrink-to), such as a tree to one of its branches, and often stays larger.

Let the method that calls itself [make its value with `ctx.Generate` and a body](../how-to/generate-recursive-structures.md#build-the-value-in-a-method-of-your-own), and use the context of that body inside it. Each call then has a strategy of its own, and the calls don't change. The code fix does that.

```csharp
// Triggers CON121:
static int Leaves(IGenerationContext ctx, int depth) =>
    depth > 0 && ctx.Generate(Strategy.Booleans())
        ? Leaves(ctx, depth - 1) + Leaves(ctx, depth - 1)
        : 1;

// Better:
static int Leaves(IGenerationContext ctx, int depth) =>
    ctx.Generate(inner => depth > 0 && inner.Generate(Strategy.Booleans())
        ? Leaves(inner, depth - 1) + Leaves(inner, depth - 1)
        : 1);
```

A class can keep the context in a field or a primary constructor parameter, and call itself through several methods. The warning is then on the calls of the method that the others come back to, and there is no code fix:

```csharp
class Maker(IGenerationContext ctx)
{
    public int Make(int depth) => depth > 0 && ctx.Generate(Strategy.Booleans()) ? Sum(depth) : 1;

    // Triggers CON121: Make(depth - 1)
    private int Sum(int depth) => Make(depth - 1) + Make(depth - 1);
}

// Better:
class BetterMaker(IGenerationContext ctx)
{
    public int Make(int depth) => ctx.Generate(inner => new BetterMaker(inner).MakeHere(depth));

    private int MakeHere(int depth) => depth > 0 && ctx.Generate(Strategy.Booleans()) ? Sum(depth) : 1;

    private int Sum(int depth) => Make(depth - 1) + Make(depth - 1);
}
```

Without a class that keeps the context, the analyzer only sees a method that calls itself directly. It says nothing about static methods that call each other, where the same advice holds.

## Source generator diagnostics

The source generator also reports errors and warnings.

### Types with `[GenerateStrategy]` (CON200 to CON204)

| ID | Severity | Description |
|---|---|---|
| CON200 | Error | The type has no constructor that can be used, or only properties with a `set`, which would keep their default values |
| CON201 | Error | The type isn't `partial` |
| CON202 | Warning | The type of a constructor parameter has no strategy, so this type gets none either |
| CON203 | Error | The type has more than one `partial` constructor |
| CON204 | Error | The type has both a primary constructor and a `partial` one |

### Calls of `Strategy.For<T>()` (CON310 to CON315)

These are about types without `[GenerateStrategy]`, except for CON313. [Strategy.For&lt;T&gt;()](generate-for.md#strategyfort-call-site-diagnostics) says how to fix them.

| ID | Severity | Description |
|---|---|---|
| CON310 | Error | The interface has no strategy. The message says why |
| CON311 | Error | The abstract type has no strategy. The message says why |
| CON312 | Error | The type, or one that it is made of, has no strategy. The message says why |
| CON313 | Warning | `[GenerateStrategy]` types contain each other, and none has `[StrategyMaxDepth]` |
| CON314 | Error | `[DefaultStrategy]` can't be used on this class |
| CON315 | Warning | The test project can't see a subclass of a `closed` class, so it is never generated |

### Abstract types with `[GenerateStrategy]` (CON205, CON300 to CON302)

| ID | Severity | Description |
|---|---|---|
| CON205 | Warning | A type that inherits from the abstract one has no `[GenerateStrategy]`, so it is never generated |
| CON300 | Error | The base type isn't abstract |
| CON301 | Error | The base type isn't a class or record. Interfaces don't work |
| CON302 | Error | No type in the project inherits from it and has `[GenerateStrategy]` |

> [!NOTE]
> Only subtypes in the same project are included, and CON205 doesn't warn about others. See [Sealed hierarchy strategies](../explanation/sealed-hierarchy-strategies.md#only-the-project-of-the-base-type).

## xUnit1051 on `Property` methods

xUnit v3 warns with xUnit1051 when a call in a test doesn't pass a cancellation token. Conjecture turns that off for calls to the methods of `Property`, where the token is optional. Pass one to a property that runs for long, so that it stops when the test run is cancelled:

```csharp
await Property.ForAll(strategy, assertion, cancellationToken: TestContext.Current.CancellationToken);
```

Calls inside the property still get the warning.

## Suppressing diagnostics

In one place:

```csharp
#pragma warning disable CON101
var multiples = Strategy.Integers(0, 1_000_000).Where(n => n % 3 == 0);
#pragma warning restore CON101
```

In the whole project, in `.editorconfig`:

```ini
[*.cs]
dotnet_diagnostic.CON101.severity = none
```
