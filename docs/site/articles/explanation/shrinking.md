# Understanding shrinking

When a property test fails, Conjecture doesn't just report the first counterexample it found — it searches for a simpler one. This process is called **shrinking**, and it's what separates a useful property testing tool from a noise generator.

## Why shrinking matters

Suppose your property fails on:

```text
items = [847, -29341, 0, 5, 1024, -7, 42, 331, 0, -88, 16]
```

Which elements matter? Is the length important? The sign? Without shrinking you'd spend time investigating red herrings.

With shrinking, Conjecture reduces this to something like:

```text
items = [0]
```

Now the bug is obvious — the code fails on a list with a single element.

## How shrinking works

A strategy doesn't make a value directly. It asks for a series of simple choices, such as "a number from 0 to 100" or "`true` or `false`", and builds the value from the answers. The strategy for `int` asks for one number. The strategy for `List<int>` asks before each element whether there is another one, and then for the element. A strategy made with `Strategy.Compose` asks for whatever the strategies in it ask for, one after another.

So:
- Behind every generated value is a list of choices
- The same choices, given to the same strategy, always make the same value
- A shorter list, or one with smaller numbers, nearly always makes a simpler value

Shrinking changes the choices, not the value. It doesn't need to know anything about the type. It looks for fewer and smaller choices that still make the test fail.

## The shrink passes

After finding a failing example, Conjecture runs shrink passes in three groups. When a group makes progress it starts over with the first one, so the passes that remove the most always get the next try. It ends when no pass finds anything.

| Pass | What it does |
|---|---|
| **First group** | |
| DeleteElements | Removes elements from lists, strings, sets and dictionaries, and steps from stateful test sequences: all at once, then half, down to single ones |
| SplitWideCharacters | Replaces emoji and other characters that take two `char`s with two simple ones |
| ZeroBlocks | Sets values to their minimum, also starting with all at once |
| SimplerCharacters | Replaces many characters of a long text at once, for bugs that need letters or digits |
| ReplaceWideCharacters | Replaces an emoji everywhere at once with another character, for bugs that need one that repeats |
| **Second group** | |
| FloatSimplification | Looks for floating-point numbers with fewer decimals, closer to zero |
| CloseValues | Lowers two values by the same amount, for bugs that need them close together, such as overlapping periods |
| IntegerReduction | Finds the smallest number that still fails, by bisection |
| EqualValues | Lowers equal values together, for bugs that need two of them |
| BlockSwapping | Sorts neighbors to get the smaller ones first, many at once and then in pairs |
| **Third group** | |
| IntervalDeletion, DeleteBlocks | Remove any 8, 4, 2 or 1 values in a row |
| LowerCount | Lowers a number that decides how many values come after it, and removes the values that are too many |
| PeriodLength | Makes a period shorter and moves the start of another one with it, for bugs that need one to start exactly when the other ends |
| Redistribution | Moves as much as possible from one number to the next, for bugs that depend on a sum |
| LexMinimize | Lowers numbers in other steps, for bugs that only even numbers or multiples of 3 have |
| StringAware, NumericAware | Try simpler characters, and lower the numbers inside a text |
| DeleteCommandPairs | Removes two steps from stateful test sequences that only make sense together, such as opening and closing a file |

The passes interact: a smaller number from IntegerReduction may allow DeleteElements to remove more.

Your test runs once for each candidate, so the number of candidates decides how long shrinking takes. Conjecture never runs the same one twice, and a typical bug takes 50 to 200 runs. In an example with more than 1,000 values, it stops trying to lower a value after 30 equal ones had to stay.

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
| `only this value fails` | The same, for the lowest or highest value that the strategy makes |
| `fails with 3 or more items` | The size of a list or string decides |
| `fails like this from 13 to 19` | A value outside of the limits fails as well, but in another way |

An argument without a remark has no simple pattern, such as a test that only fails for odd numbers. Limits are for integers, floating-point numbers, `decimal`, dates, times and durations, when the strategy's value reaches the test unchanged. A nullable number or a number changed by `Select` gets no limits.

When a record, tuple or other object has no remark of its own, Conjecture changes its parts one at a time instead:

```text
order = Order { Id = 1, Day = 2026-01-01, Quantity = 101 }  // Quantity: fails from 101 up; Id, Day: every value tried fails
```

This works for your own types, `Strategy.Compose`, `Strategy.Tuples`, `Zip`, `Select` and `from … select`, also when they are nested, as in `Buyer.Age: fails from 18 up`. A part needs a property, field or tuple item that has the value exactly as the strategy gave it. A part that others depend on, such as a start before an end, gets no remark, because the others would change with it.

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

Conjecture avoids this entirely. Because shrinking works on the choices, any value that can be generated can be shrunk — including types composed with `Strategy.Compose`, types involving `SelectMany`, and custom `IStrategyProvider<T>` implementations. The quality of shrinking depends only on how well the passes reduce the choices, not on the complexity of the type.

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

Every failure is tied to a seed — the start of the random numbers that led to the failing example. The message of a new failure has it:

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

A seed gives the same examples only with the same version of Conjecture and the same test. See [Seeds](../reference/versions.md#seeds).

## Further reading

- [Tutorial 4: Shrinking Explained](../tutorials/04-shrinking-explained.md) — interactive walkthrough
- [How to reproduce a failure](../how-to/reproduce-a-failure.md)
- [How to generate recursive structures](../how-to/generate-recursive-structures.md) — how recursive shrinking works
