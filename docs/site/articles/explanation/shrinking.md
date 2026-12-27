# Understanding shrinking

When a property test fails, Conjecture doesn't just report the first counterexample it found — it searches for a simpler one. This process is called **shrinking**, and it's what separates a useful property testing tool from a noise generator.

## Why shrinking matters

Suppose your property fails on:

```text
List<int> { 847, -29341, 0, 5, 1024, -7, 42, 331, 0, -88, 16 }
```

Which elements matter? Is the length important? The sign? Without shrinking you'd spend time investigating red herrings.

With shrinking, Conjecture reduces this to something like:

```text
List<int> { 1 }
```

Now the bug is obvious — the code fails on any single-element list.

## How byte-stream shrinking works

Conjecture's engine is built around a key insight: instead of generating values directly, every generated value is read from a **byte buffer**. The strategy for `int` reads some bytes and interprets them as an integer. The strategy for `List<int>` reads a length, then reads that many integers. The strategy for a custom type composed with `Strategy.Compose` reads bytes in whatever order the factory function draws them.

This means:
- Every generated value has a corresponding byte buffer
- The same buffer, replayed through the same strategy, always produces the same value
- A shorter or lexicographically smaller buffer often produces a simpler value

Shrinking operates on the buffer, not the value. The shrinker doesn't need to know anything about the type being generated — it just tries to find a smaller buffer that still produces a failing input.

## The shrink passes

After finding a failing buffer, Conjecture runs shrink passes in three groups. When a group makes progress it starts over with the first one, so the passes that remove the most always get the next try. It ends when no pass finds anything.

| Pass | What it does |
|---|---|
| **First group** | |
| DeleteElements | Removes elements from lists, strings, sets and dictionaries, and steps from stateful test sequences: all at once, then half, down to single ones |
| ZeroBlocks | Sets values to their minimum, also starting with all at once |
| SplitWideCharacters | Replaces emoji and other characters that take two `char`s with two simple ones |
| CommandSequence | Removes the last steps of stateful test sequences |
| **Second group** | |
| FloatSimplification | Looks for floating-point numbers with fewer decimals, closer to zero |
| IntegerReduction | Finds the smallest number that still fails, by bisection |
| EqualValues | Lowers equal values together, for bugs that need two of them |
| BlockSwapping | Sorts neighbors to get the smaller ones first, many at once and then in pairs |
| **Third group** | |
| IntervalDeletion, DeleteBlocks | Remove any 8, 4, 2 or 1 values in a row |
| Redistribution | Moves as much as possible from one number to the next, for bugs that depend on a sum |
| LexMinimize | Lowers numbers in other steps, for bugs that only even numbers or multiples of 3 have |
| StringAware, NumericAware | Try simpler characters, and lower the numbers inside a text |
| DeleteCommandPairs | Removes two steps from stateful test sequences that only make sense together, such as opening and closing a file |

The passes interact: a smaller number from IntegerReduction may allow DeleteElements to remove more.

Your test runs once for each candidate, so the number of candidates decides how long shrinking takes. Conjecture never runs the same one twice, and a typical bug takes 50 to 200 runs.

## When shrinking stops

Shrinking ends when no pass finds a smaller example, or after one minute. The message says so if the time ran out, because a smaller example may then exist. An example that takes longer than the deadline is skipped, so one that hangs doesn't hold up the rest.

## Which other values fail

The smallest example shows one value for each argument, but not whether that value matters. So after shrinking, Conjecture changes one argument at a time, runs the test again, and adds a remark:

```text
name = ""     // every value tried fails
count = 1001  // fails from 1001 up
```

Here the bug has nothing to do with the name, and the code goes wrong above 1000.

| Remark | Meaning |
|---|---|
| `every value tried fails` | 50 random values all failed, so the argument probably doesn't matter |
| `every value tried fails, except 5` | Often a test that needs two arguments to be different |
| `fails from 13 to 19` | The limits, found by bisection. The values next to them pass |
| `fails above 1000` | 1000 passes, and the value right after it fails. For numbers with fractions, dates and times |
| `-1 and 1 pass` | Only this value fails, as far as Conjecture can tell |
| `fails with 3 or more items` | The size of a list or string decides |
| `fails like this from 13 to 19` | A value outside of the limits fails as well, but in another way |

An argument without a remark has no simple pattern, such as a test that only fails for odd numbers. Limits are for integers, floating-point numbers, `decimal`, dates, times and durations, when the strategy's value reaches the test unchanged. A nullable number or a number changed by `Select` gets no limits.

**A remark is a hint, not a proof.** It describes the values that Conjecture tried, with all other arguments as they are in the example. A single value that passes among millions is easily missed.

This takes about 25 to 200 more runs of the failing test, and ends after 2 seconds. A test that passes doesn't run more often. Set `ExplainFailures = false` to turn it off, for example when each run is expensive:

```csharp
[PropertyTest(ExplainFailures = false)]
public bool My_property(int value) => ...;
```

## One bug at a time

A smaller example may fail because of another bug. Conjecture only keeps an example that fails in the same way as the first one: with the same type of exception, thrown from the same place in your code. For an assertion, that is the line with the assertion.

## Why universal shrinking works

Earlier property testing frameworks (QuickCheck, FsCheck) use type-directed shrinking: every generator comes with a `shrink` function that knows how to produce "simpler" values of that type. Integers shrink toward zero; lists shrink by removing elements; and so on.

This works well for simple types but breaks down for complex ones. If you build a custom generator by composing simpler generators, you have to write a custom shrinker that understands your composition — and the composition of shrinkers is fragile.

Conjecture avoids this entirely. Because shrinking operates on the byte buffer, any value that can be generated can be shrunk — including types composed with `Strategy.Compose`, types involving `SelectMany`, and custom `IStrategyProvider<T>` implementations. The quality of shrinking depends only on how well the byte passes reduce the buffer, not on the complexity of the type.

The practical result: a deeply nested custom object type built from a `Strategy.Compose` factory shrinks just as well as a plain integer.

## What shrinking produces

For common types:
- **Integers** shrink toward zero
- **Floats/doubles** shrink toward zero, and prefer few decimals: a test that fails above 1000 ends on 1001, not on 1000.0000000000001
- **Strings** shrink toward shorter strings with simpler characters (spaces, `"a"`)
- **Collections** shrink by removing elements, then shrinking remaining elements
- **Enums** shrink toward the first declared value
- **Recursive structures** shrink toward shallower trees and simpler leaf values
- **State machine runs** shrink by removing commands, then simplifying command arguments

## Seed and reproducibility

Every failure is tied to a seed — the initial state of the PRNG that produced the failing byte buffer. The seed is reported in every failure message:

```text
Falsifying example found after 47 examples (shrunk 31 times)
value = 42
Reproduce with: [PropertyTest(Seed = 0xDEADBEEF12345678)]
System.InvalidOperationException: 42 is too large
Before shrinking:
value = 1785221475
```

The message shows the smallest failing example, what it throws, and the example that failed first. To reproduce the exact sequence that led to the failure (not just the shrunk counterexample), pin the seed:

```csharp
[PropertyTest(Seed = 0xDEADBEEF12345678)]
public bool My_property(int value) => ...;
```

## Further reading

- [Tutorial 4: Shrinking Explained](../tutorials/04-shrinking-explained.md) — interactive walkthrough
- [How to reproduce a failure](../how-to/reproduce-a-failure.md)
- [How to generate recursive structures](../how-to/generate-recursive-structures.md) — how recursive shrinking works
