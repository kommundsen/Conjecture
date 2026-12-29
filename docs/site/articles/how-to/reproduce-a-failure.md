# How to reproduce a failure

Run the test again. Conjecture [saved the example](manage-example-database.md) and tries it first.

If you don't have the saved example, for example because the test failed in CI, use the seed from the message:

```text
Falsifying example found after 47 examples (shrunk 31 times)
value = 42  // fails from 42 up
Reproduce with: [PropertyTest(Seed = 0xDEADBEEF12345678)]
System.InvalidOperationException: 42 is too large
Before shrinking:
value = 1785221475
```

The remark after `//` says [which other values fail](../explanation/shrinking.md#which-other-values-fail). When a message shows [several failures](find-several-bugs.md), they have the same seed, and one run with it repeats them all. A message that says `Saved by an earlier run` has no seed.

## Pin the seed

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

Each run now has the same input. Remove the seed when the bug is fixed, so that the test gets new input again.

> [!NOTE]
> The seed only works with the same version of Conjecture and the same parameters. It can also change with [constants or calls](../reference/strategies.md#constants-from-your-code) in the code under test. To keep the failing input while you work on the fix, add it as an [`[Example]`](../reference/attributes.md#example), or with [`[ExamplesFromMethod]`](../reference/attributes.md#examplesfrommethod) if it is a record.

To pin the seed for all tests while you debug:

```csharp
[assembly: ConjectureSettings(Seed = 0xDEADBEEF12345678)]
```

## See also

- [How to find the input that crashes or hangs a test](find-crashes-and-hangs.md)
- [How to export counterexamples to files](export-repros.md)
- [Seeds](../reference/versions.md#seeds)
