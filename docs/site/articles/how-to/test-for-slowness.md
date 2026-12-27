# How to test code for slowness

`Property.ForAllSizes` runs a method with larger and larger arrays, and fails when the time grows too fast. It finds a loop inside a loop, which is quick with the ten items of a normal test and slow with a hundred thousand.

## Write the test

This method searches the whole list for each number:

```csharp
public static class Numbers
{
    public static List<int> RemoveDuplicates(int[] numbers)
    {
        List<int> unique = [];
        foreach (var number in numbers)
        {
            if (!unique.Contains(number))
            {
                unique.Add(number);
            }
        }

        return unique;
    }
}
```

Give a strategy for one item, and run the method:

```csharp
public class NumbersTests
{
    [Fact]
    public async Task RemoveDuplicates_StaysFast()
    {
        await Property.ForAllSizes(
            Strategy.Integers<int>(),
            numbers => Numbers.RemoveDuplicates(numbers),
            Growth.Linear);
    }
}
```

- **`Growth.Linear`** is the default: twice as many items may take about twice as long. Sorting passes too.
- **`Growth.Quadratic`** allows four times as long.

A test takes about a second, and up to four for slow methods. Conjecture tries random, sorted, reversed and equal items. It also searches for small inputs that are slow, and repeats a part of them.

## Read the failure

```text
The time grows too fast: about quadratic, but Growth.Linear is allowed.
     160 items   0.011 ms
   1,156 items   0.144 ms
   8,596 items   4.257 ms
  58,094 items  30.726 ms
Twice as many items take about 3.4 times as long.
Input: random items, such as -26480, -406332936, -726168933, 1668315371, 16216358, 1073741825, -2147483647, 1261621915
Reproduce with: new ConjectureSettings { Seed = 0x2A }
```

`Input` says which kind of input was slow, with a few of its items. When one item is slow on its own, it shows that instead, such as `' ' repeated`. The seed repeats the inputs, but the times differ a little in each run.

Here, a `HashSet<int>` instead of the list fixes it.

## Test a method that takes text

Use a strategy for characters, and make the string yourself:

```csharp
await Property.ForAllSizes(Strategy.Chars(), characters => Parser.Parse(new string(characters)));
```

When the code under test has a regular expression, Conjecture tries the characters in its pattern more often. To test only a regular expression, [`Strategy.ReDoSStrings`](audit-regex-for-redos.md) is more thorough.

## Know the limits

- **A pass doesn't prove that no input is slow.** A rare one can be missed.
- **Only arrays and text.** Trees and other objects can't be made larger.
- **Only work on the test's own thread counts.** Waiting, `async` code, databases and `Parallel` can't be tested.
- **Read a LINQ query to its end.** `numbers => numbers.Where(IsValid)` does no work. Add `.ToList()`.
- **Code that is always slow passes.** The test only looks at how the time grows.
- **The method must not throw.** If it does for some items, catch the exception in the test, or use a strategy that only gives valid ones.
- **A method that never ends blocks the test,** because .NET can't stop it. The sizes go up in small steps, so this is unlikely.

A busy machine makes the test slower, but should not make it fail: it measures the time that the processor works for the test, and measures again before it fails. On a system other than Linux, macOS and Windows, such as a browser, it uses the time on the clock, and a busy machine can make it fail.

## See also

- [How to audit a regex for catastrophic backtracking](audit-regex-for-redos.md)
- [How to find race conditions](find-race-conditions.md)
- [Reference: Settings](../reference/settings.md)
