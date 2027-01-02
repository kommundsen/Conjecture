# Understanding shrinking

When a test fails, Conjecture looks for a smaller input that also fails. An input such as this:

```text
items = [847, -29341, 0, 5, 1024, -7, 42, 331, 0, -88, 16]
```

becomes this, and you can see that the code fails for a list with one item:

```text
items = [0]
```

## How shrinking works

A strategy makes a value from random choices, such as "a number from 0 to 100". The strategy for `int` makes one choice. The one for `List<int>` chooses before each item whether there is another one, and then the item.

The same choices always give the same value, and fewer or smaller choices nearly always give a simpler one. So Conjecture shrinks the choices, not the value. It changes them, makes a new value, and keeps it if the test still fails.

This is why it works for every strategy without code from you. In QuickCheck and FsCheck, a generator needs a shrink function for its type.

## What values shrink to

- **Numbers:** toward zero, with few decimals. A test that fails above 1000 ends on 1001 for a `double`, not on 1000.0000000000001
- **Strings:** shorter, with simple characters such as a space or `a`
- **Collections:** fewer items, then simpler ones
- **Enums:** the first value
- **Recursive structures:** fewer levels
- **State machines:** fewer commands, then simpler ones

For a recursive structure, Conjecture also tries to replace a value with one inside it. It only sees the inner values that come from a strategy of their own. A method that builds a whole tree inside one `Strategy.Compose` needs [one more line](../how-to/generate-recursive-structures.md#build-the-value-in-a-method-of-your-own). With such inner values, fewer levels count before fewer choices. `depth > 0 && ctx.Generate(Strategy.Booleans())` makes no choice at depth 0, so a tree with fewer levels can need more of them.

## The shrink passes

You don't need to know this to use Conjecture. A pass is one way to make the choices simpler. There are three groups. When a group finds something, Conjecture starts again with the first one. It ends when no pass finds anything.

| Pass | What it does |
|---|---|
| **First group** | |
| DeleteElements | Removes elements from lists, strings, sets and dictionaries, and steps from stateful test sequences: all at once, then half, down to single ones |
| SplitWideCharacters | Replaces emoji and other characters that take two `char`s with two simple ones |
| ZeroBlocks | Sets values to their minimum, also starting with all at once |
| SimplerCharacters | Replaces many characters of a long text at once, for bugs that need letters or digits |
| ReplaceWideCharacters | Replaces an emoji everywhere at once with another character, for bugs that need one that repeats |
| UseInnerValue | Replaces a value with one of the same kind inside it, such as `-(-(1 + 2))` with `1 + 2`, and leaves out levels that a recursive structure doesn't use |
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

## When shrinking stops

Shrinking stops when nothing smaller fails, or after one minute. A [time limit for the test](../reference/settings.md#limit-the-time-of-a-test) can end it sooner. The message says so if the time ran out. Most bugs take 50 to 200 runs of the test. An example that takes longer than the deadline is skipped.

In an example with more than 1,000 values, Conjecture stops trying to lower a value after 30 equal ones had to stay.

## Which other values fail

After shrinking, Conjecture changes one argument at a time, and says which other values fail:

```text
name = ""     // every value tried fails
count = 1001  // fails from 1001 up
```

Here the name doesn't matter, and the code goes wrong above 1000.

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

An argument without a remark has no simple pattern, such as a test that fails for odd numbers. Limits work for numbers, dates, times and durations. They don't work for nullable numbers, or numbers changed by `Select`.

For a record, tuple or other object, Conjecture changes its parts one at a time:

```text
order = Order { Id = 1, Day = 2026-01-01, Quantity = 101 }  // Quantity: fails from 101 up; Id, Day: every value tried fails
```

This also works for objects inside others, as in `Buyer.Age: fails from 18 up`. A part gets a remark only if a property, field or tuple item has the value exactly as the strategy gave it, and no other part depends on it.

A remark can be wrong, because Conjecture only tries some values. It keeps the other arguments as they are in the example.

This takes about 25 to 200 more runs of a failing test, and at most 2 seconds. To turn it off:

```csharp
[PropertyTest(ExplainFailures = false)]
public bool My_property(int value) => ...;
```

## One bug at a time

A smaller input can fail because of another bug. Conjecture only keeps it if it fails in the same way: with the same type of exception, from the same place in your code. For an assertion, that is its line.

## Seed

The message of a new failure has the smallest example, what it throws, the seed, and the first example that failed:

```text
Falsifying example found after 47 examples (shrunk 31 times)
value = 42
Reproduce with: [PropertyTest(Seed = 0xDEADBEEF12345678)]
System.InvalidOperationException: 42 is too large
Before shrinking:
value = 1785221475
```

Set the seed to run the same examples again:

```csharp
[PropertyTest(Seed = 0xDEADBEEF12345678)]
public bool My_property(int value) => ...;
```

This needs the same version of Conjecture and the same test. See [Seeds](../reference/versions.md#seeds).

## See also

- [How to reproduce a failure](../how-to/reproduce-a-failure.md)
- [How to find several bugs in one run](../how-to/find-several-bugs.md)
