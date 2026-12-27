# Tutorial 4: Shrinking Explained

When Conjecture finds a failing test input, it doesn't stop there. It automatically **shrinks** the input to find the smallest, simplest value that still triggers the failure. This tutorial explains how and why.

## Why Shrinking Matters

Suppose your property test fails with this counterexample:

```text
items = [847, -29341, 0, 5, 1024, -7, 42, 331, 0, -88, 16]
```

Which elements matter? Is the length important? The sign? Without shrinking, you'd waste time investigating red herrings.

With shrinking, Conjecture reduces this to something like:

```text
items = [0]
```

Now the bug is obvious — the code fails on single-element lists.

## How It Works

Conjecture works like Python's Hypothesis. A strategy builds each value from a series of simple choices, such as "a number from 0 to 100". Conjecture notes them, and shrinks the choices instead of the value:

1. **Find a failure** — generate examples until one fails.
2. **Make the choices simpler** — leave some out, or take smaller numbers.
3. **Build the value again** — the same strategy makes a value from the new choices.
4. **Keep it if the test still fails** — and go on until nothing simpler fails.

This means shrinking is **universal** — it works for any type, any strategy, with no custom shrinker code.

## Shrinking in Practice

### Numbers Shrink Toward Zero

```csharp
[PropertyTest]
public bool Ints_are_small(int value) => value is > -100 and < 100;
```

Counterexample: `-100`, one of the two values closest to zero that violate the property.

### Strings Shrink Toward Short and Simple

```csharp
[PropertyTest]
public bool Strings_are_short(string value) => value.Length < 5;
```

Counterexample: `"     "` (5 spaces) — the shortest string that violates the length check, using the simplest possible characters.

### Collections Shrink by Removing Elements

```csharp
[PropertyTest]
public bool Lists_are_sorted(List<int> items)
{
    for (int i = 1; i < items.Count; i++)
        if (items[i] < items[i - 1]) return false;
    return true;
}
```

Counterexample: `[0, -1]` — the shortest list that isn't sorted, with values close to zero.

## Which Other Values Fail

After shrinking, Conjecture tries other values around the smallest example, and says which of them fail too:

```text
name = ""     // every value tried fails
count = 1001  // fails from 1001 up
```

So the name doesn't matter here, and the bug begins at 1001. See [Which other values fail](../explanation/shrinking.md#which-other-values-fail).

## What You Don't Need to Do

Unlike some property-based testing frameworks, Conjecture does **not** require:

- Writing custom shrinkers per type
- Annotating types with shrink hints
- Choosing between "integrated" vs. "type-based" shrinking

Shrinking is built into the engine. If you can generate it, Conjecture can shrink it.

## Next

[Tutorial 5: Framework Adapters](05-framework-adapters.md) — use Conjecture with xUnit v3, NUnit or MSTest.
