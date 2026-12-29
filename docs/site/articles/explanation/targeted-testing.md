# Understanding targeted testing

Some bugs only show up for input that is rarely generated, such as a very long list or a deep tree. With targeted testing, you give Conjecture a number, such as the length of the list, and it looks for input that makes the number larger or smaller.

## How it works

A test with `Property.Maximize` or `Property.Minimize` runs in two parts:

1. **Half of the examples are generated as usual.** Conjecture remembers the one with the best number. [`TargetingProportion`](../reference/settings.md) changes how many.
2. **The other half start from the best one.** Conjecture changes one drawn number at a time, up or down. The steps double while the result gets better, and then get smaller again. When nothing helps any more, it tries random changes.

Together they use at most `MaxExamples` examples.

The number doesn't affect shrinking. A failure still shrinks to the smallest input that fails, not to the one with the highest number.

## When it helps

Use it when you can measure how close an input is to the bug:

- The size or depth of the input, for code that is slow or crashes for large ones
- The room that is left before a limit

It doesn't help when all inputs are about as likely to fail, or when there is no such number.

Conjecture may get stuck on an input where every small change makes the number worse, although a better one exists. So it doesn't always find the best input. For slow code, [`Property.ForAllSizes`](../how-to/test-for-slowness.md) is often the better choice.

## Several numbers

Give each number a label:

```csharp
Property.Maximize(NodeCount(graph), "nodes");
Property.Maximize(EdgeCount(graph), "edges");
```

They take turns, one example each, so each gets fewer examples. If the numbers belong together, one number that combines them often works better.

## See also

- [How to use targeted testing](../how-to/use-targeted-testing.md)
- [Reference: Settings](../reference/settings.md)
