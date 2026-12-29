# Porting Guide: Hypothesis to Conjecture

What you know from Python's Hypothesis, and how to write it in Conjecture. Shrinking works the same way.

## Main differences

- **You rarely choose a strategy.** Conjecture picks one from the type of the parameter, also for your own types.
- **LINQ instead of `map`, `filter` and `flatmap`.** You can also write `from ... in ... select ...`.
- **No profiles.** Use `[assembly: ConjectureSettings(...)]` for all tests, and `[PropertyTest(...)]` for one.

## Core concepts

| Hypothesis (Python) | Conjecture (.NET) | Notes |
|---|---|---|
| `@given(...)` | `[PropertyTest]` attribute | Attribute-driven; strategy resolved from parameter types |
| `@example(1, "foo")` | `[Example(1, "foo")]` | Explicit cases run before generated ones |
| `@example(Order("A1"))` | `[ExamplesFromMethod(nameof(Orders))]` | For values that an attribute can't hold. `Orders` returns them |
| `@settings(max_examples=500)` | `[PropertyTest(MaxExamples = 500)]` | Attribute properties or `ConjectureSettings` record |
| `assume(x > 0)` | `Property.Assume(x > 0)` | Skips the example |
| `event("empty")` | `Property.Label("empty", items.Count == 0)` | Can also [require a share](how-to/see-what-was-tested.md#require-a-share) |
| `target(score)` | `Property.Maximize(score)`, `Property.Minimize(score)` | See [targeted testing](how-to/use-targeted-testing.md) |
| `RuleBasedStateMachine` | `IStateMachine<TState, TCommand>` | See [stateful systems](how-to/test-stateful-systems.md) |
| `note(message)` | None | Write to the output of your test framework |

## Strategies

| Hypothesis | Conjecture | Notes |
|---|---|---|
| `st.integers()` | `Strategy.Integers<T>()` | For all integer types, such as `int`, `long` and `byte`. |
| `st.integers(min_value=0, max_value=100)` | `Strategy.Integers<int>(0, 100)` | |
| `st.floats()` | `Strategy.Doubles()` / `Strategy.Floats()` | Separate methods for `double` and `float` |
| `st.booleans()` | `Strategy.Booleans()` | |
| `st.text()` | `Strategy.Strings()` | |
| `st.text(min_size=1, max_size=50)` | `Strategy.Strings(minLength: 1, maxLength: 50)` | `size` → `length` |
| `st.binary(min_size=a, max_size=b)` | `Strategy.Arrays<byte>(Strategy.Integers<byte>(), a, b)` | Generic array factory, any element strategy |
| `st.just(value)` | `Strategy.Constant(value)` | |
| `st.lists(x, unique_by=f)` | `Strategy.Lists(x, distinctBy: f)` | |
| `st.sampled_from([a, b, c])` | `Strategy.ElementOf([a, b, c])` | Accepts `IReadOnlyList<T>` |
| `st.permutations(values)` | `Strategy.Permutations(values)` | Returns `Strategy<T[]>` |
| `st.lists(st.sampled_from(values), unique=True)` | `Strategy.Subsets(values)` | Keeps the order of `values` |
| `st.from_type(MyEnum)` | `Strategy.Enums<MyEnum>()` | |
| `st.none() \| strategy` | `strategy.OrNull()` | About 10% of the values are `null` |
| `st.tuples(st.integers(), st.text())` | `Strategy.Tuples(Strategy.Integers<int>(), Strategy.Strings())` | Up to 4 elements |
| `st.lists(st.integers())` | `Strategy.Lists(Strategy.Integers<int>())` | Returns `Strategy<List<T>>` |
| `st.lists(st.integers(), min_size=1, max_size=10)` | `Strategy.Lists(Strategy.Integers<int>(), minSize: 1, maxSize: 10)` | |
| `arrays(...)` for NumPy | `Strategy.Arrays(Strategy.Integers<int>(), minSize: 0, maxSize: 100)` | Returns `Strategy<T[]>` |
| `st.frozensets(st.integers())` | `Strategy.Sets(Strategy.Integers<int>())` | Returns `Strategy<HashSet<T>>` |
| `st.dictionaries(st.text(), st.integers())` | `Strategy.Dictionaries(Strategy.Strings(), Strategy.Integers<int>())` | Returns `Strategy<Dictionary<TKey, TValue>>` |
| `st.one_of(st_a, st_b)` | `Strategy.OneOf(stratA, stratB)` | Can have weights: `Strategy.OneOf((9, stratA), (1, stratB))` |
| `st.builds(MyClass, ...)` | A parameter of that type, or `Strategy.For<MyClass>()` | A source generator writes the strategy; see [Your own types](how-to/use-source-generators.md) |

For `st.register_type_strategy`, put [`[DefaultStrategy]`](how-to/use-source-generators.md#limit-the-values) on a provider.

## Combinators

| Hypothesis | Conjecture | LINQ equivalent |
|---|---|---|
| `strategy.map(f)` | `strategy.Select(f)` | `select` clause |
| `strategy.filter(f)` | `strategy.Where(f)` | `where` clause |
| `strategy.flatmap(f)` | `strategy.SelectMany(f)` | `from ... in ...` |
| — | `strategy.Zip(other)` | Pairs two strategies |
| — | `strategy.OrNull()` | Wraps `T` in `T?` |
| — | `strategy.WithLabel("name")` | Name of the value in the failure message of `Property.ForAll` |

`@st.composite` can be a query or `Strategy.Compose`:

```csharp
// Python Hypothesis:
// @st.composite
// def person(draw):
//     name = draw(st.text(min_size=1))
//     age = draw(st.integers(min_value=0, max_value=150))
//     return Person(name, age)

// Conjecture, as a LINQ query:
var personStrategy =
    from name in Strategy.Strings(minLength: 1, maxLength: 50)
    from age in Strategy.Integers<int>(0, 150)
    select new Person(name, age);

// Conjecture, in ordinary code (like @st.composite):
var personStrategy = Strategy.Compose<Person>(ctx =>
{
    var name = ctx.Generate(Strategy.Strings(minLength: 1, maxLength: 50));
    var age = ctx.Generate(Strategy.Integers<int>(0, 150));
    return new Person(name, age);
});
```

## Parameters

| Hypothesis | Conjecture | When to use |
|---|---|---|
| `@given(st.integers())` | Automatic from type | From the type of the parameter |
| `@given(custom_strategy)` | `[From<MyProvider>]` | Custom `IStrategyProvider<T>` |
| — | `[FromMethod("MethodName")]` | Static factory on test class returns `Strategy<T>` |

## Settings

| Hypothesis `settings(...)` | `ConjectureSettings` / `[PropertyTest]` | Default |
|---|---|---|
| `max_examples=100` | `MaxExamples = 100` | 100 |
| `database=...` | `SaveExamples = true` | `true` |
| `deadline=timedelta(milliseconds=200)` | `DeadlineMilliseconds = 200` | no deadline |
| `report_multiple_bugs=True` | `ReportMultipleBugs = true` | `true` |
| — | `Seed = 42UL` | random |
| — | `MaxUnsatisfiedRatio = 200` | 200 |
| — | `ExamplesPath = "examples/"` | next to the test's source file |

For all tests:

```csharp
// Python:
// settings.register_profile("ci", max_examples=1000)
// settings.load_profile("ci")

// Conjecture:
[assembly: ConjectureSettings(MaxExamples = 1000)]
```

To test longer in CI, set the environment variable `CONJECTURE_DURATION_SECONDS`. See [How to test longer in CI](how-to/test-longer-in-ci.md).
