# How to test code for slowness

`Property.ForAllSizes` runs a method with larger and larger inputs, and fails when the time grows too fast. That finds a loop inside a loop, which is quick with ten items and slow with a hundred thousand. It also finds [stack overflows](#find-crashes-from-nested-input) and [calls that never end](#find-calls-that-never-end).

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

Conjecture tries random, sorted, reversed and equal items. It also looks for small inputs that are slow, and repeats a part of them. A test takes about 10 seconds, and longer on a busy machine.

Use `[Fact]`, `[Test]` or `[TestMethod]`, not `[PropertyTest]`. One call already tries many inputs, and `[PropertyTest]` repeats all of it for each example. If you need `[PropertyTest]` for its parameters, set `MaxExamples` to a low number, or the test takes many minutes.

## Read the failure

```text
The time grows too fast: about quadratic, but Growth.Linear is allowed.
     160 items   0.011 ms
   1,156 items   0.144 ms
   8,596 items   4.257 ms
  58,094 items  30.726 ms
Twice as many items take about 3.4 times as long.
Input: random items, such as -26480, -406332936, -726168933, 1668315371, 16216358, 1073741825, -2147483647, 1261621915
Reproduce with: new GrowthOptions { Seed = 0x2A }
```

`Input` says which kind of input was slow, with a few of its items. To use the seed, pass `options: new() { Seed = 0x2A }`. It repeats the inputs, but not the exact times.

To fix this one, use a `HashSet<int>` instead of the list.

## Test a method that takes text

Use a strategy for characters, and make the string yourself:

```csharp
await Property.ForAllSizes(Strategy.Chars(), characters => Parser.Parse(new string(characters)));
```

If the code has a regular expression, Conjecture tries the characters in its pattern more often. To test only a regular expression, [`Strategy.ReDoSStrings`](audit-regex-for-redos.md) is more thorough.

For formats such as HTML or Markdown, give pieces of text instead of characters. If the method trims its text, also put something around the items. Otherwise a long run of spaces is gone before the slow part sees it:

```csharp
var pieces = Strategy.ElementOf(["# ", "a", " ", "\n"]);
await Property.ForAllSizes(pieces, items => Parser.Parse("x\n" + string.Concat(items) + "x"));
```

## Find crashes from nested input

A method that calls itself for each level of its input can fill the stack. .NET then ends the whole process, and no `catch` can stop that. A text of 20 KB can be enough. This method counts the brackets at the start of a text:

```csharp
public static class Nested
{
    public static int CountLevels(string text, int start = 0)
    {
        return start < text.Length && text[start] == '('
            ? 1 + CountLevels(text, start + 1)
            : 0;
    }
}
```

The test is the same as for slowness:

```csharp
await Property.ForAllSizes(Strategy.Chars(), characters => Nested.CountLevels(new string(characters)));
```

```text
A larger input ends the process with a stack overflow, because the calls get deeper with each item.
   2,048 items    128 KB of the stack
   8,192 items    512 KB of the stack
  32,768 items  2,048 KB of the stack
  65,536 items  4,096 KB of the stack
About 16,000 items fill a stack of 1 MB, and most threads have 1 to 8 MB.
If the input is never that deep, pass options: new() { AllowDeepCalls = true }.
Input: '(' repeated
Reproduce with: new GrowthOptions { Seed = 0x2A }
```

To fix the method, refuse input that is nested too deep, as `System.Text.Json` does after 64 levels, or use a loop with a `Stack<T>`. Calling `RuntimeHelpers.EnsureSufficientExecutionStack()` for each level works too.

If the input can't get that deep, such as a tree that keeps itself balanced in real use, turn the check off:

```csharp
await Property.ForAllSizes(size => MakeDeepTree(size), tree => tree.ToText(), options: new() { AllowDeepCalls = true });
```

## Find calls that never end

A loop that doesn't move on for some inputs runs forever. This method counts the names in a text such as `Dear {name}`. When a `}` is missing, `IndexOf` returns -1, and the search starts again at 0:

```csharp
public static class Template
{
    public static int CountNames(string text)
    {
        var count = 0;
        var start = 0;
        while ((start = text.IndexOf('{', start)) >= 0)
        {
            count++;
            start = text.IndexOf('}', start) + 1;
        }

        return count;
    }
}
```

The test fails when one call takes longer than 30 seconds:

```csharp
await Property.ForAllSizes(
    Strategy.ElementOf(['{', '}', 'a']),
    characters => Template.CountNames(new string(characters)));
```

```text
The method didn't finish within 30 seconds with 12 items. It never ends, or it is far too slow for this input.
The call can't be stopped, so it goes on until the test process ends, and can slow down other tests.
1 of the items is enough: the call didn't finish within 3 seconds either.
Input: ['{']
Reproduce with: new GrowthOptions { Seed = 0x2A }
```

Conjecture also looks for a smaller part of the input that never ends, and shows that.

.NET can't stop a call. It goes on in the background and can slow down the other tests, so fix this failure first.

There is no time limit while a debugger is attached, so you can pause the test and see where the call is.

## Test a method that takes a tree

Some code is only slow for some shapes of a tree. In this search tree, `ToText` copies the text of a node again for each node above it. That is slow when the tree is deep:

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
Reproduce with: new GrowthOptions { Seed = 0x2A }
```

`ToText` also calls itself for each level, so once it's fast, the test reports [that it can fill the stack](#find-crashes-from-nested-input).

This works for every input that can be made from items. For a graph, an item can be a pair of numbers that says which two nodes to connect.

### Make the input yourself

When you know which shape can be slow, or when there are no items to make it from, give a function that makes the input for a size:

```csharp
await Property.ForAllSizes(size => MakeDeepTree(size), tree => tree.ToText());
```

- **The size is the number of parts,** such as the nodes of a tree, and not its depth.
- **Only this kind of input is tested.** For another one, such as a balanced tree, write another test.

## Know the limits

- **A pass doesn't prove that no input is slow.** A rare one can be missed.
- **Making the input should be fast too.** Its time doesn't count, but if it is slow, only small sizes are tried.
- **Only work on the test's own thread counts.** Waiting, `async` code, databases and `Parallel` can't be tested.
- **Nested input is only found on 64-bit Windows, Linux and macOS,** and only when a few items that repeat make it. For text such as `{"a":{"a":`, use a strategy with pieces like `{"a":`.
- **Test one method at a time for nested input.** When a method in the test stops with `EnsureSufficientExecutionStack()`, the whole test counts as safe, also when another method in it isn't.
- **A method that never stops calling itself still ends the process,** also for a small input.
- **A method that uses more than about 48 KB of the stack for each call can fail although it stops in time.** Set `AllowDeepCalls` for it.
- **Read a LINQ query to its end.** `numbers => numbers.Where(IsValid)` does no work. Add `.ToList()`.
- **Code that is always slow passes.** The test only looks at how the time grows.
- **An input that you make from a size must have the same kind of items at every size.** Otherwise a fast method can fail.
- **The method must not throw.** If it does for some items, catch the exception in the test, or use a strategy that only gives valid ones.
- **In a browser, a method that never ends blocks the test,** because it runs on the only thread.

A busy machine makes the test slower, but should not make it fail, because only the processor time of the test counts. A browser can't measure that, so there it can fail.

## See also

- [How to audit a regex for catastrophic backtracking](audit-regex-for-redos.md)
- [How to find race conditions](find-race-conditions.md)
- [Reference: Settings](../reference/settings.md)
