# How to reproduce a failure

A Conjecture failure message includes the seed that generated the counterexample. Pin it to replay the exact same inputs on every run.

A message that says `Saved by an earlier run` has no seed. The example comes from the [example database](../explanation/example-database.md), so run the test again to reproduce it.

## Find the seed in the failure output

```text
Falsifying example found after 47 examples (shrunk 31 times)
value = 42  // fails from 42 up
Reproduce with: [PropertyTest(Seed = 0xDEADBEEF12345678)]
System.InvalidOperationException: 42 is too large
Before shrinking:
value = 1785221475
```

When the message shows [several failures](find-several-bugs.md), they have the same seed, and one run with it repeats them all.

The remark after `//` says [which other values fail](../explanation/shrinking.md#which-other-values-fail).

## Pin the seed with `[PropertyTest(Seed = ...)]`

# [xUnit v3](#tab/xunit-v3)

```csharp
[PropertyTest(Seed = 0xDEADBEEF12345678)]
public bool My_property(int value) => ...;
```

# [NUnit](#tab/nunit)

```csharp
[PropertyTest(Seed = 0xDEADBEEF12345678)]
public bool My_property(int value) => ...;
```

# [MSTest](#tab/mstest)

```csharp
[PropertyTest(Seed = 0xDEADBEEF12345678)]
public void My_property(int value) { ... }
```

***

The test now runs the same inputs deterministically every time. Debugging, adding logging, and stepping through the property all work with the exact failing case.

> [!NOTE]
> A seed belongs to a version of Conjecture and to the test as it was. After an update, or after a change to the test's parameters, it gives [other inputs](../reference/versions.md#seeds). Some inputs are also [constants from your code](../reference/strategies.md#constants-from-your-code). So it can also change with the constants or calls in the code under test. To keep the failing case while you work on the fix, use `[Example(...)]` with the values from the message, or [`[ExamplesFromMethod]`](../reference/attributes.md#examplesfrommethod) if they are records.

## Remove the seed once the bug is fixed

After fixing the bug, remove the `Seed` attribute:

```csharp
// Remove this line once the bug is fixed:
// [PropertyTest(Seed = 0xDEADBEEF12345678)]
[PropertyTest]
public bool My_property(int value) => ...;
```

The property resumes random exploration and will find new counterexamples if the fix is incomplete.

## Pin via `[ConjectureSettings]` (assembly-level)

To fix the seed for all tests during a debugging session:

```csharp
[assembly: ConjectureSettings(Seed = 0xDEADBEEF12345678)]
```

> [!WARNING]
> Assembly-level seed pinning makes all tests in the assembly deterministic. Remove it before committing.

## See also

- [How to find the input that crashes or hangs a test](find-crashes-and-hangs.md)
- [How to export repros to files](export-repros.md) — save shrunk counterexamples as artifacts
- [Reference: Settings](../reference/settings.md) — `Seed` and other `[PropertyTest]` settings
