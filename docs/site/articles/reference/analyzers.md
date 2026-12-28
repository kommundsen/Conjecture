# Roslyn analyzers reference

Conjecture includes Roslyn analyzers bundled in `Conjecture.Core`. They activate automatically — no additional packages needed.

## Diagnostic rules

### CON101: High-rejection `Where()` predicate

**Severity:** Warning  
**Target:** `.Where()` predicates that compare with a constant, such as `n % 1_000 == 0`, or are always `false`.

A filter that rejects most values makes the test slow, and Conjecture may stop it. The analyzer doesn't look into methods, so `.Where(IsPrime)` gets no warning. Filters that keep about half of the values, such as `n % 2 == 0`, get none either. The analyzer can't tell how many values are equal to the constant in other cases. If many are, [suppress the warning](#suppressing-diagnostics).

```csharp
// Triggers CON101:
var thousands = Strategy.Integers<int>(0, 1_000_000).Where(n => n % 1_000 == 0);

// Better: make such values
var thousands = Strategy.Integers<int>(0, 1_000).Select(n => n * 1_000);
```

### CON102: Sync-over-async inside `[PropertyTest]`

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

### CON103: Strategy bounds are inverted

**Severity:** Error  
**Target:** Strategy factory calls where `min > max`.

```csharp
// Triggers CON103:
Strategy.Integers<int>(100, 0); // min (100) > max (0)

// Fix:
Strategy.Integers<int>(0, 100);
```

### CON104: `Property.Assume(false)` always skips

**Severity:** Warning  
**Target:** Unconditional `Property.Assume(false)` calls.

Every example is skipped — the test is effectively disabled.

```csharp
// Triggers CON104:
Property.Assume(false);  // test is useless
```

### CON105: `[GenerateStrategy]` provider exists but `[From<T>]` not used

**Severity:** Info  
**Target:** Parameters whose type has a `[GenerateStrategy]`-generated provider, but `[From<T>]` is absent.

```csharp
[GenerateStrategy]
public partial record Money(decimal Amount, string Currency);

// Triggers CON105:
[PropertyTest]
public bool Test(Money money) => ...;

// Better:
[PropertyTest]
public bool Test([From<MoneyStrategyProvider>] Money money) => ...;
```

### CON107: Non-deterministic operation in `[PropertyTest]`

**Severity:** Warning  
**Target:** Calls to `Guid.NewGuid()`, `DateTime.Now`, `DateTime.UtcNow`, `DateTimeOffset.Now`, `DateTimeOffset.UtcNow`, `Random.Shared`, `new Random()`, `Environment.TickCount`, or `Environment.TickCount64` inside a `[PropertyTest]` method.

Non-deterministic operations break shrink reproducibility.

```csharp
// Triggers CON107:
[PropertyTest]
public bool Bad(int x)
{
    Guid id = Guid.NewGuid();  // CON107
    return id != Guid.Empty;
}

// Better: inject randomness via a strategy parameter
[PropertyTest]
public bool Good([From<GuidStrategy>] Guid id) => id != Guid.Empty;
```

### CON108: Redundant `Property.Assume` given strategy constraint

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

// Fix: remove the redundant assumption
[PropertyTest]
public bool Good([From<PositiveInts>] int x) => x * 2 > x;
```

### CON109: No strategy found for `[PropertyTest]` parameter

**Severity:** Warning  
**Target:** `[PropertyTest]` method parameters whose type isn't a [supported type](generate-for.md#supported-types), without `[From<T>]` or `[FromMethod]`.

```csharp
// Triggers CON109:
[PropertyTest]
public bool Bad(MyCustomType x) => x is not null;  // CON109

// Fix: add [GenerateStrategy] to the type or use [From<T>]
[PropertyTest]
public bool Good([From<MyCustomTypeStrategy>] MyCustomType x) => x is not null;
```

### CON110: Async `[PropertyTest]` without `await`

**Severity:** Info  
**Target:** `[PropertyTest]` methods declared `async` that contain no `await` expression.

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
**Target:** Calls to `Property.Maximize(…)` or `Property.Minimize(…)` in a method not decorated with `[PropertyTest]`. These calls throw an `InvalidOperationException` outside a property test.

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
**Target:** Calls to `Property.ForAll`, `Property.ForAllEqual`, `Property.ForAllParallel`, `Property.ForAllSizes` and `Property.ForAllFaults` whose task is dropped.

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

### CON113: Suggest named method

**Severity:** Info  
**Target:** `.Where()` predicates that match a named method: `.Positive()`, `.Negative()`, `.NonZero()`, `.NonEmpty()`.

A code fix is available. This rule was called CJ0050 before 0.33.0.

```csharp
// Triggers CON113:
var pos = Strategy.Integers<int>().Where(x => x > 0);  // CON113

// Fix: use the named method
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
- a function passed to `Property.ForAll`, `Property.ForAllEqual`, `Property.ForAllParallel` or `Property.ForAllFaults`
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

### CON119: Setting that `ForAllSizes` ignores

**Severity:** Warning  
**Target:** `new ConjectureSettings { … }` or `settings with { … }`, passed to `Property.ForAllSizes`.

`ForAllSizes` decides itself how many inputs it tries and for how long. It only uses `Seed` and `UseCodeConstants`, so another setting does nothing.

```csharp
// Triggers CON119:
await Property.ForAllSizes(Strategy.Integers<int>(), numbers => Array.Sort(numbers),
    settings: new() { MaxExamples = 1000 });  // CON119

// Fix: leave it out
await Property.ForAllSizes(Strategy.Integers<int>(), numbers => Array.Sort(numbers));
```

Settings from a variable or from `[assembly: ConjectureSettings]` get no warning, because other tests can use them too.

## Source generator diagnostics

The `[GenerateStrategy]` source generator reports its own set of diagnostics:

### Concrete type diagnostics (CON200–CON204)

| ID | Severity | Description |
|---|---|---|
| CON200 | Error | No accessible constructor found on `[GenerateStrategy]` type, or its only properties have a `set` accessor and would keep their default values |
| CON201 | Error | `[GenerateStrategy]` type is not `partial` |
| CON202 | Warning | Constructor parameter type has no strategy, so none is generated for this type either |
| CON203 | Error | Type has more than one `partial` constructor |
| CON204 | Error | Type has both a primary constructor and a `partial` one |

### `Strategy.For<T>()` call-site diagnostics (CON310–CON313)

These fire at `Strategy.For<T>()` or `[From<T>]` call sites. See [Reference: Strategy.For&lt;T&gt;()](generate-for.md#strategyfort-call-site-diagnostics) for resolution steps.

| ID | Severity | Description |
|---|---|---|
| CON310 | Error | `Strategy.For<T>()` target is an interface |
| CON311 | Error | `Strategy.For<T>()` target is abstract with no `[GenerateStrategy]` subtypes |
| CON312 | Error | `Strategy.For<T>()` target, or a type it is made of, has no strategy |
| CON313 | Warning | Mutually recursive `[GenerateStrategy]` types without `[StrategyMaxDepth]` |

### Sealed hierarchy diagnostics (CON205, CON300–CON302)

These fire when `[GenerateStrategy]` is applied to an abstract class (hierarchy mode).

| ID | Severity | Description |
|---|---|---|
| CON205 | Warning | Concrete subtype of `[GenerateStrategy]`-decorated abstract base lacks `[GenerateStrategy]`; it will not be included in the generated `OneOf` strategy |
| CON300 | Error | `[GenerateStrategy]` base type is not abstract |
| CON301 | Error | `[GenerateStrategy]` base type is not a class or record (interfaces are not supported) |
| CON302 | Error | No concrete `[GenerateStrategy]`-decorated subtypes found in compilation |

> [!NOTE]
> The generator only detects subtypes in the same compilation. Subtypes defined in external assemblies are silently excluded — CON205 does not fire for them. See [Understanding sealed hierarchy strategies](../explanation/sealed-hierarchy-strategies.md#the-same-compilation-constraint) for details.

## xUnit1051 on `Property` methods

xUnit v3 warns with xUnit1051 when a call in a test doesn't pass a cancellation token. Conjecture turns that off for calls to the methods of `Property`, where the token is optional. Pass one to a property that runs for long, so that it stops when the test run is cancelled:

```csharp
await Property.ForAll(strategy, assertion, cancellationToken: TestContext.Current.CancellationToken);
```

Calls inside the property still get the warning.

## Suppressing diagnostics

Per-location:

```csharp
#pragma warning disable CON101
var multiples = Strategy.Integers(0, 1_000_000).Where(n => n % 3 == 0);
#pragma warning restore CON101
```

Project-wide via `.editorconfig`:

```ini
[*.cs]
dotnet_diagnostic.CON101.severity = none
```
