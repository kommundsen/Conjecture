# How to compare old and new code

`Property.ForAllEqual` runs two implementations with the same generated input, and fails when they give different answers. Use it to check that refactoring didn't change what the code does, or to check a fast method against a simple one.

You don't write down what the answers should be. The old code gives them.

## Write the test

Say that you make this method faster:

```csharp
public sealed record Summary(int Count, int Largest, List<int> Sorted);

public static class Statistics
{
    public static Summary Summarize(List<int> numbers)
    {
        var largest = 0;
        foreach (var number in numbers)
        {
            largest = Math.Max(largest, number);
        }

        return new(numbers.Count, largest, [.. numbers.Order()]);
    }
}
```

Copy the old version to the test project, under another name. Then compare the two:

```csharp
public static class OldStatistics
{
    public static Summary Summarize(List<int> numbers)
    {
        List<int> sorted = [.. numbers];
        sorted.Sort();
        return new(sorted.Count, sorted.Count == 0 ? 0 : sorted[^1], sorted);
    }
}

public class StatisticsTests
{
    [Fact]
    public async Task Summarize_WorksAsBefore()
    {
        await Property.ForAllEqual(
            Strategy.Lists(Strategy.Integers<int>(-100, 100)),
            numbers => OldStatistics.Summarize(numbers),
            numbers => Statistics.Summarize(numbers));
    }
}
```

The implementation that is right comes first. When the refactoring is done, delete the test and the old code.

For a method with several parameters, pass a strategy that makes a tuple of them.

## Read the failure

```text
Falsifying example found after 14 examples (shrunk 3 times)
value = [-1]
Reproduce with: new ConjectureSettings { Seed = 0x43961B88B8D2982D }
The implementations give different answers:
  expected  Summary { Count = 1, Largest = -1, Sorted = [-1] }
  actual    Summary { Count = 1, Largest = 0, Sorted = [-1] }
First difference, at Largest: 0, not -1
```

The new code starts at 0, so it is wrong when all numbers are negative.

## Know what counts as equal

- **Exceptions** are answers too. Both implementations must throw the same type, and the message can differ.
- **Collections** are equal when their elements are, also in a record. The order counts, but not in a set or dictionary.
- **A type with an `Equals` that you wrote** uses it.
- **Other records and structs** compare all their fields, and **other classes** their public properties and fields.

If small differences don't matter, pass a comparer:

```csharp
await Property.ForAllEqual(
    Strategy.Doubles(0, 1000),
    x => OldPrice.WithTax(x),
    x => NewPrice.WithTax(x),
    EqualityComparer<double>.Create((x, y) => Math.Abs(x - y) < 0.001));
```

If both implementations throw for every input, the test fails, because it compared no results. This happens when random text goes to a parser. Use a strategy that also makes [valid input](../reference/string-strategies.md).

## Compare methods that change their input

Each implementation gets an input of its own, so one can't disturb the other. Return the input to compare what happened to it:

```csharp
await Property.ForAllEqual(
    Strategy.Arrays(Strategy.Integers<int>()),
    numbers => { OldSort.Sort(numbers); return numbers; },
    numbers => { NewSort.Sort(numbers); return numbers; });
```

## Compare asynchronous methods

Both functions can return a `Task` or a `ValueTask`. If only the new code is asynchronous, wrap the old answer:

```csharp
await Property.ForAllEqual(
    Strategy.Integers<int>(1, 100),
    id => Task.FromResult(OldStore.Find(id)),
    id => NewStore.FindAsync(id));
```

## Compare classes with state

Generate a list of calls, and return what each of them answered:

```csharp
await Property.ForAllEqual(
    Strategy.Lists(Strategy.Integers<int>(0, 5)),
    keys =>
    {
        var cache = new OldCache(capacity: 3);
        return keys.Select(key => cache.GetOrAdd(key)).ToList();
    },
    keys =>
    {
        var cache = new NewCache(capacity: 3);
        return keys.Select(key => cache.GetOrAdd(key)).ToList();
    });
```

## Know the limits

- **A bug in both implementations stays hidden.** The test only finds differences.
- **Answers must be repeatable.** Leave out random values and the current time.
- **Of an endless sequence, only the first 10,000 elements are compared.** The same goes for any sequence that doesn't know its length, such as a LINQ query.
- **A method passed by its name**, as in `ForAllEqual(strategy, Old.Run, New.Run)`, doesn't use the [assembly settings](../reference/settings.md) of the test project. Use lambdas, or pass `settings`.

## See also

- [How to test chains of calls](test-chains-of-calls.md), such as LINQ queries, on two implementations
- [How to test stateful systems](test-stateful-systems.md)
- [Reference: Test with a strategy](../reference/strategies.md#test-with-a-strategy)
