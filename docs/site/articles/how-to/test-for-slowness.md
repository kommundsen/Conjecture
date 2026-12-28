# How to test code for slowness

`Property.ForAllSizes` runs a method with larger and larger inputs, and fails when the time grows too fast. It finds a loop inside a loop, which is quick with the ten items of a normal test and slow with a hundred thousand.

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

A test usually takes up to 10 seconds, sometimes a few seconds more, and longer on a busy machine. After 10 seconds, it tries no more kinds of input, but it still finishes the one that it measures. Conjecture tries random, sorted, reversed and equal items. It also searches for small inputs that are slow, and repeats a part of them.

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

When the code under test has a regular expression, Conjecture tries the characters in its pattern more often, and repeats parts of it, such as the `<!--` of `<!--.*?-->`. It can also help to give pieces of text instead of characters, such as `Strategy.ElementOf(["<p>", "<", " "])`, and to join them with `string.Concat`. To test only a regular expression, [`Strategy.ReDoSStrings`](audit-regex-for-redos.md) is more thorough.

A method that trims its text can hide a slow run of spaces. A text of only spaces is empty after `Trim()`, so the slow part never sees them. Conjecture also tries a repeated piece between other ones, but it can't try them all. When the method trims, write a second test that puts text around the items:

```csharp
var pieces = Strategy.ElementOf(["# ", "a", " ", "\n"]);
await Property.ForAllSizes(pieces, items => Parser.Parse("x\n" + string.Concat(items) + "x"));
```

The line break before the items matters for a pattern that only looks at the start of a line.

## Test a method that takes a tree

Some code is only slow for some shapes of a tree. This search tree doesn't keep itself balanced, and `ToText` copies the text of a node again for each node above it. That is fast, until the tree is deep:

```csharp
public class SearchTree(int value)
{
    private SearchTree? left;
    private SearchTree? right;

    public static SearchTree From(int[] numbers)
    {
        var root = new SearchTree(numbers[0]);
        foreach (var number in numbers)
        {
            root.Add(number);
        }

        return root;
    }

    public void Add(int number)
    {
        if (number < value)
        {
            if (left is null) left = new(number); else left.Add(number);
        }
        else if (number > value)
        {
            if (right is null) right = new(number); else right.Add(number);
        }
    }

    public string ToText() => $"({left?.ToText()} {value} {right?.ToText()})";
}
```

Give a strategy for one item, a function that makes the tree from an array of items, and the method. Only the time of the method counts:

```csharp
await Property.ForAllSizes(
    Strategy.Integers<int>(),
    numbers => SearchTree.From(numbers),
    tree => tree.ToText());
```

Conjecture finds that sorted numbers make it slow, because they give a deep tree:

```text
The time grows too fast: about quadratic, but Growth.Linear is allowed.
     28 items   0.004 ms
    118 items   0.039 ms
    856 items   0.823 ms
  5,005 items  35.331 ms
Twice as many items take about 3.2 times as long.
Input: sorted items, such as -2147483648, -1553158459, -424124987, -14, 7, 383318867, 1579605322, 2147483647
Reproduce with: new ConjectureSettings { Seed = 0x2A }
```

This works for every input that can be made from items. For a graph, an item can be a pair of numbers that says which two nodes to connect.

### Make the input yourself

When you know which shape can be slow, or when there are no items to make it from, give a function that makes the input for a size:

```csharp
await Property.ForAllSizes(size => MakeDeepTree(size), tree => tree.ToText());
```

- **The size is the number of parts,** such as the nodes of a tree. Don't use it as the depth of a full tree: each level would double the work, and the test would call that exponential.
- **Only this kind of input is tested.** For another one, such as a balanced tree, write another test.

## Know the limits

- **A pass doesn't prove that no input is slow.** A rare one can be missed.
- **Making the input should be fast too.** Its time doesn't count, but when it takes long, the sizes stay small, and a slow method can be missed.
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
