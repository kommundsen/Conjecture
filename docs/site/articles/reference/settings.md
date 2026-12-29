# Settings reference

`ConjectureSettings` controls engine behavior per-test or across an assembly.

## Settings precedence

Settings are resolved in this order (most specific wins):

1. The environment variable [`CONJECTURE_DURATION_SECONDS`](#run-longer-without-changing-the-code), which only sets the duration
2. `[PropertyTest]` attribute — per-test overrides
3. `[assembly: ConjectureSettings]` — assembly-level defaults
4. Built-in defaults — `ConjectureSettings` record defaults

## Complete settings table

| Property | Type | Default | Description |
|---|---|---|---|
| `MaxExamples` | `int` | `100` | Number of generated examples per test. Must be > 0. |
| `Duration` | `TimeSpan?` | `null` | How long to test. The usual run is repeated with new seeds until the time is up or an example fails. `null` = one run. On the attributes, use `DurationSeconds` (`0` = one run). |
| `Seed` | `ulong?` | `null` | Fixed PRNG seed for reproducibility. `null` = random. On the attributes, leave it out for a random seed. Another version of Conjecture gives [other examples](versions.md#seeds) for the same seed. |
| `SaveExamples` | `bool` | `true` | Persist and replay failing examples across runs, and remember the input that [crashes the test process](../how-to/find-crashes-and-hangs.md). |
| `ExamplesPath` | `string?` | `null` | Folder for the saved examples. A relative path starts at the project folder. By default, each example is next to the source file of its test. |
| `Deadline` | `TimeSpan?` | `null` | Per-example timeout, which also ends [a test that hangs](../how-to/find-crashes-and-hangs.md#when-a-test-never-ends). An example that is only slow is tried again, and must be too slow twice to fail the test. `null` = no deadline. On the attributes, use `DeadlineMilliseconds` (int milliseconds; `0` = no deadline). |
| `MemoryLimitMegabytes` | `int?` | `null` | How much memory an example may allocate. Memory that is freed again counts too, and memory outside of .NET doesn't. `null` = no limit. On the attributes, `0` = no limit. `Property.ForAllParallel` ignores it. See [How to test damaged files](../how-to/test-damaged-files.md). |
| `MaxUnsatisfiedRatio` | `int` | `200` | How many examples may be rejected for each one that is tested, before Conjecture stops the test. Must be ≥ 0. |
| `UseTargeting` | `bool` | `true` | Enable or disable the targeted testing phase (hill climbing after generation). |
| `TargetingProportion` | `double` | `0.5` | Fraction of `MaxExamples` reserved for targeting. Must be in `[0.0, 1.0)`. |
| `Logger` | `ILogger` | the test output | Structured logging sink. Without a test of xUnit v3, NUnit or MSTest, and in a property inside another one, it writes nothing by default. |
| `UseCodeConstants` | `bool` | `true` | Try the constants in the code that a test calls. See [Constants from your code](strategies.md#constants-from-your-code). |
| `ExplainFailures` | `bool` | `true` | Say in the failure message which other values fail. See [Which other values fail](../explanation/shrinking.md#which-other-values-fail). |
| `ReportMultipleBugs` | `bool` | `true` | Look for other bugs after the first failing example, for at most 5 seconds, and report up to 5 different failures. See [How to find several bugs in one run](../how-to/find-several-bugs.md). |
| `ExportReproduction` | `bool` | `false` | Write the shrunk counterexample to a `.cs` file when a `[PropertyTest]` fails. |
| `ReproductionPath` | `string` | `".conjecture/repros/"` | Folder for exported repro files. A relative path starts at the project folder. **Start the name of the folder with a dot,** or the next build compiles the files too. See [Configure the output path](../how-to/export-repros.md#configure-the-output-path). Used when `ExportReproduction = true`. |

## `[PropertyTest]` attribute properties

`[PropertyTest]` has these properties. `[assembly: ConjectureSettings]` has them too, plus `ExamplesPath` and `MaxUnsatisfiedRatio`. The defaults apply when neither attribute sets a value:

| Property | Type | Default | Notes |
|---|---|---|---|
| `MaxExamples` | `int` | `100` | |
| `DurationSeconds` | `int` | `0` | `0` = one run |
| `Seed` | `ulong` | not set | Not set = random seed |
| `SaveExamples` | `bool` | `true` | |
| `DeadlineMilliseconds` | `int` | `0` | `0` = no deadline |
| `MemoryLimitMegabytes` | `int` | `0` | `0` = no limit |
| `UseTargeting` | `bool` | `true` | |
| `TargetingProportion` | `double` | `0.5` | |
| `UseCodeConstants` | `bool` | `true` | |
| `ExplainFailures` | `bool` | `true` | |
| `ReportMultipleBugs` | `bool` | `true` | |
| `ExportReproduction` | `bool` | `false` | |
| `ReproductionPath` | `string` | `".conjecture/repros/"` | Start the name of the folder with a dot, or the next build compiles the files too |

## Assembly-level defaults

Apply settings to all tests in an assembly:

```csharp
// In any .cs file in your test project:
using Conjecture;

[assembly: ConjectureSettings(MaxExamples = 500, SaveExamples = false)]
```

A value on `[PropertyTest]` always wins, even when it equals the default. `Property.ForAll`, `Property.ForAllEqual` and `Property.ForAllParallel` use the assembly settings too, unless you pass a `ConjectureSettings`. `Property.ForAllInterfaceRules` uses those of the assembly that has the type. `Property.ForAllSizes` has [options of its own](#options-of-propertyforallsizes). `Property.ForAllFaults` takes no settings, because nothing in it is random.

## Options of `Property.ForAllSizes`

`ForAllSizes` decides itself how many inputs it tries and for how long, so it takes a `GrowthOptions` instead of a `ConjectureSettings`:

```csharp
await Property.ForAllSizes(Strategy.Integers<int>(), numbers => Array.Sort(numbers), options: new() { Seed = 42 });
```

| Property | Type | Default | Notes |
|---|---|---|---|
| `AllowDeepCalls` | `bool` | `false` | Whether the calls may [get deeper with each item](../how-to/test-for-slowness.md#find-crashes-from-nested-input) |
| `Seed` | `ulong?` | `null` | `null` = the seed of the assembly settings, or a random one |
| `UseCodeConstants` | `bool?` | `null` | `null` = as in the assembly settings, or `true` |

The overload without a strategy only takes `AllowDeepCalls`. With one of the others it throws an `ArgumentException`, because nothing in it is random.

## Run longer without changing the code

Set the environment variable `CONJECTURE_DURATION_SECONDS` to run every property for that many seconds, for example in a build at night. See [How to test longer in CI](../how-to/test-longer-in-ci.md).

- **It wins over all other settings,** also over a duration in the code.
- **It must be a whole number,** 1 or more. Any other value makes the tests fail, so that a typing error doesn't go unnoticed.
- **`MaxExamples` still counts for each run.** The time can end in the middle of a run, but at least one example is tested.
- **`Property.ForAllSizes` ignores it,** because it decides itself how long it measures.
- **`Property.ForAllFaults` ignores it on its own,** because each run would be the same. Inside a `[PropertyTest]` or a `Property.ForAll`, it runs again for each new example.
- **A `Property.ForAll` inside another property ignores it.** So do the assembly settings there. Only a `Duration` in its own settings counts.

## Programmatic settings

The `ConjectureSettings` record is immutable and supports `with` expressions:

```csharp
ConjectureSettings defaults = new();
ConjectureSettings ci = defaults with { MaxExamples = 1000, SaveExamples = false };
ConjectureSettings debug = defaults with { Seed = 42UL, Deadline = TimeSpan.FromSeconds(30) };
```

## Common configurations

### CI — more examples, no database

```csharp
[assembly: ConjectureSettings(MaxExamples = 1000, SaveExamples = false)]
```

### Debugging — reproduce a specific failure

```csharp
[PropertyTest(Seed = 0xDEADBEEF12345678)]
public bool Debugging_this_test(int value) => ...;
```

### Per-example deadline — catch performance regressions

```csharp
[PropertyTest(DeadlineMilliseconds = 1000)]
public bool Sort_is_fast(List<int> items)
{
    MySort.Sort(items);
    return true;
}
```

### Relaxed filtering — heavy `Property.Assume` usage

```csharp
[assembly: ConjectureSettings(MaxExamples = 500, MaxUnsatisfiedRatio = 500)]
```

## See also

- [How to reproduce a failure](../how-to/reproduce-a-failure.md)
- [How to manage the example database](../how-to/manage-example-database.md)
- [How to use targeted testing](../how-to/use-targeted-testing.md)
