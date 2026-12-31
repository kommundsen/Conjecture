# Settings reference

Settings apply to one test or to all tests in an assembly.

## Which one wins

The first of these that has a value:

1. The environment variable [`CONJECTURE_DURATION_SECONDS`](#run-longer-without-changing-the-code), which sets the duration and turns off the time limit
2. `[PropertyTest]`, for one test
3. `[assembly: ConjectureSettings]`, for all tests
4. The defaults in the table below

## All settings

`[PropertyTest]` has all of these except `ExamplesPath`, `MaxUnsatisfiedRatio` and `Logger`. `[assembly: ConjectureSettings]` has all except `Logger`. `Property.ForAll` takes a `ConjectureSettings` with all of them.

| Property | Type | Default | Description |
|---|---|---|---|
| `MaxExamples` | `int` | `100` | How many examples to generate for each test. Must be > 0. |
| `Duration` | `TimeSpan?` | `null` | How long to test. The usual run is repeated with new seeds until the time is up or an example fails. `null` = one run. On the attributes, use `DurationSeconds` (`0` = one run). |
| `TimeLimit` | `TimeSpan?` | `null` | How long the whole test may take, together with shrinking. See [Limit the time of a test](#limit-the-time-of-a-test). `null` = no limit. On the attributes, use `TimeLimitSeconds` (`0` = no limit). |
| `Seed` | `ulong?` | `null` | Repeats the same examples. `null` = random. On the attributes, leave it out for a random seed. Another version of Conjecture gives [other examples](versions.md#seeds) for the same seed. |
| `SaveExamples` | `bool` | `true` | Save failing examples and run them again next time. Also remembers the input that [crashes the test process](../how-to/find-crashes-and-hangs.md). |
| `ExamplesPath` | `string?` | `null` | Folder for the saved examples. A relative path starts at the project folder. By default, each example is next to the source file of its test. |
| `Deadline` | `TimeSpan?` | `null` | Time limit for each example, which also ends [a test that hangs](../how-to/find-crashes-and-hangs.md#when-a-test-never-ends). It includes the time to make the input. An example that is only slow is tried again, and must be too slow twice to fail the test. One that never ends fails after twice the deadline, and at least 5 seconds after it (30 seconds for the first example of a test). `null` = no deadline. On the attributes, use `DeadlineMilliseconds` (int milliseconds; `0` = no deadline). |
| `MemoryLimitMegabytes` | `int?` | `null` | How much memory an example may allocate. Memory that is freed again counts too, and memory outside of .NET doesn't. `null` = no limit. On the attributes, `0` = no limit. `Property.ForAllParallel` ignores it. See [How to test damaged files](../how-to/test-damaged-files.md). |
| `MaxUnsatisfiedRatio` | `int` | `200` | How many examples may be rejected for each one that is tested, before Conjecture stops the test. Must be ≥ 0. |
| `UseTargeting` | `bool` | `true` | Use [targeted testing](../how-to/use-targeted-testing.md), if the test calls `Property.Maximize` or `Property.Minimize`. |
| `TargetingProportion` | `double` | `0.5` | How much of `MaxExamples` goes to targeted testing. From 0 up to, but not including, 1. |
| `Logger` | `ILogger` | the test output | Where to write [logs](../how-to/configure-logging.md). Without a test of xUnit v3, NUnit or MSTest, and in a property inside another one, it writes nothing by default. |
| `UseCodeConstants` | `bool` | `true` | Try the constants in the code that a test calls. See [Constants from your code](strategies.md#constants-from-your-code). |
| `ExplainFailures` | `bool` | `true` | Say in the failure message which other values fail. See [Which other values fail](../explanation/shrinking.md#which-other-values-fail). |
| `ReportMultipleBugs` | `bool` | `true` | Look for other bugs after the first failing example, for at most 5 seconds, and report up to 5 different failures. See [How to find several bugs in one run](../how-to/find-several-bugs.md). |
| `ExportReproduction` | `bool` | `false` | Write the failing example to a `.cs` file when a `[PropertyTest]` fails. |
| `ReproductionPath` | `string` | `".conjecture/repros/"` | Folder for those files. A relative path starts at the project folder. Start the name of the folder with a dot, or the next build compiles the files too. See [Configure the output path](../how-to/export-repros.md#configure-the-output-path). |

A negative `Duration`, `TimeLimit` or `Deadline` makes the test fail, on the attributes too. In code, so does `TimeSpan.Zero`.

## Settings for all tests

```csharp
// In any .cs file in your test project:
using Conjecture;

[assembly: ConjectureSettings(MaxExamples = 500, SaveExamples = false)]
```

A value on `[PropertyTest]` always wins, even when it equals the default. `Property.ForAll`, `Property.ForAllEqual`, `Property.ForAllParallel` and `Property.FindCounterexample` use the assembly settings too, unless you pass a `ConjectureSettings`. `Property.ForAllInterfaceRules` uses those of the assembly that has the type. `Property.ForAllSizes` has [options of its own](#options-of-propertyforallsizes). `Property.ForAllFaults` takes no settings, because nothing in it is random.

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

## Limit the time of a test

When one example takes seconds, a failing test can run for a minute or more, because shrinking runs the test many times. `TimeLimitSeconds` limits all of it:

```csharp
[PropertyTest(TimeLimitSeconds = 20)]
public bool Proof_is_accepted(int depth) => ...;
```

When the time is up:

- If no example failed, the test passes with the examples it has tested, and shows a warning: `ProofTests.Proof_is_accepted: The time limit of 20 s was up after 12 examples, so the test stopped early. MaxExamples is 100.` [Where you see it](#where-the-warning-shows) depends on how you run the tests. At least one example is tested. If every example so far was rejected, the test fails.
- If an example failed, the test fails with the smallest example so far, and the message says that the time limit ended the search and a smaller one may exist. The next run starts from the [saved example](../how-to/manage-example-database.md) and goes on with shrinking.

Other rules:

- An example that already runs isn't stopped, so the test can take that much longer. Set a `Deadline` too for code that may never end. The first example of a test gets up to 30 seconds after its deadline, but with a time limit it only gets until the limit, and at least 5 seconds.
- Loading and compiling the code counts too. That can take most of a very short limit in the first test of a run, and then the failing example is larger than it could be.
- Shrinking stops after one minute, also when the limit is longer. The message then says `it has a limit of 60 s`.
- Inputs from `[Example]` and `[ExamplesFromMethod]` come first. They always run, and their time doesn't count.
- When `Duration` is longer than the limit, the limit wins. `CONJECTURE_DURATION_SECONDS` turns the limit off, so that a long run at night isn't cut short.
- A `Property.ForAll` inside another property ends with the time of the outer one. The limit in the assembly settings only counts for the outer one.
- `Property.ForAllSizes` and `Property.ForAllFaults` ignore it. They decide themselves how much they run.

### Where the warning shows

| How the tests run | Warning |
|---|---|
| `dotnet test` with VSTest, the default | Always |
| `dotnet test` with Microsoft.Testing.Platform | Only with `--output Detailed`, in the output of the test. It leaves out everything about tests that pass |
| The test project as a program | Always |

It is the same for xUnit v3, NUnit and MSTest. With a `Logger` of your own, the warning only goes there.

### Timeout of the test framework

The `Timeout` of the test framework is different. It ends the test without the failing example.

## Run longer without changing the code

Set the environment variable `CONJECTURE_DURATION_SECONDS` to run every property for that many seconds, for example in a build at night. See [How to test longer in CI](../how-to/test-longer-in-ci.md).

- It wins over all other settings, also over a duration in the code.
- It must be a whole number, 1 or more. Any other value makes the tests fail, so that a typing error doesn't go unnoticed.
- It turns off `TimeLimit`. Finding the smallest failing example can then take up to a minute.
- `MaxExamples` still counts for each run. The time can end in the middle of a run, but at least one example is tested.
- `Property.ForAllSizes` ignores it, because it decides itself how long it measures.
- `Property.ForAllFaults` ignores it on its own, because each run would be the same. Inside a `[PropertyTest]` or a `Property.ForAll`, it runs again for each new example.
- A `Property.ForAll` inside another property ignores it. So do the assembly settings there. Only a `Duration` in its own settings counts.

## Settings in code

`ConjectureSettings` is a record, so you can change a copy with `with`:

```csharp
ConjectureSettings defaults = new();
ConjectureSettings ci = defaults with { MaxExamples = 1000, SaveExamples = false };
ConjectureSettings debug = defaults with { Seed = 42UL, Deadline = TimeSpan.FromSeconds(30) };
```

## Examples

### More examples in CI

```csharp
[assembly: ConjectureSettings(MaxExamples = 1000, SaveExamples = false)]
```

### Repeat a failure

```csharp
[PropertyTest(Seed = 0xDEADBEEF12345678)]
public bool Debugging_this_test(int value) => ...;
```

### Fail when an example is too slow

```csharp
[PropertyTest(DeadlineMilliseconds = 1000)]
public bool Sort_is_fast(List<int> items)
{
    MySort.Sort(items);
    return true;
}
```

### Allow more rejected examples

```csharp
[assembly: ConjectureSettings(MaxExamples = 500, MaxUnsatisfiedRatio = 500)]
```

## See also

- [How to reproduce a failure](../how-to/reproduce-a-failure.md)
- [How to manage the example database](../how-to/manage-example-database.md)
- [How to use targeted testing](../how-to/use-targeted-testing.md)
