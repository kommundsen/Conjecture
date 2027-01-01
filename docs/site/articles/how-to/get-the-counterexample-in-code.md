# How to get the counterexample in code

`Property.ForAll` throws when a property is false, and only shows the counterexample as text. When your code needs the value itself, for example in a tool that looks for mistakes, use `Property.FindCounterexample`.

## Find a counterexample

Take a function that should round a price to a multiple of 5:

```csharp
static int RoundToFive(int price) => price / 5 * 5 + (price % 5 > 2 ? 5 : 0);
```

This looks for a price that it moves by more than 2:

```csharp
Counterexample<int>? found = await Property.FindCounterexample(
    Strategy.Integers<int>(-1000, 1000),
    price => Math.Abs(RoundToFive(price) - price) <= 2);

if (found is not null)
{
    Console.WriteLine($"Wrong for {found.Value}");  // Wrong for -3
}
```

The result is the smallest counterexample, or `null` if there is none among the examples it tried. That doesn't prove that there is none. `MaxExamples` in the [settings](../reference/settings.md) says how many it tries.

As with `Property.ForAll`, the assertion can throw or return `false`, and it can be async. `found.Exception` is what it threw, or `null` if it returned `false`. So if your assertion only returns `true` or `false`, an exception means that the code under test or the assertion itself crashed:

```csharp
if (found?.Exception is { } crash)
{
    Console.WriteLine($"Crashed for {found.Value}: {crash.Message}");
}
```

## When the search throws

A search that can't test your assertion properly throws a `ConjectureException` and doesn't return `null`, if it has found no counterexample:

- An example takes longer than the `Deadline` in the settings, even when tried again, or never ends. The message shows the value, but only as text.
- Nearly every example is rejected, by `Property.Assume` or `Where`.
- A label with `atLeast:` in `Property.Label` came up too rarely.

## Use the smallest one so far

Shrinking can take a while when each example is slow. `onFound` gets the first counterexample as soon as it is found, and then each smaller one:

```csharp
var found = await Property.FindCounterexample(
    Strategy.Integers<int>(-1000, 1000),
    price => Math.Abs(RoundToFive(price) - price) <= 2,
    onFound: smaller => Console.WriteLine($"So far: {smaller.Value}"));
```

"Smaller" is meant in the way that [shrinking](../explanation/shrinking.md#how-shrinking-works) works: fewer random choices, or lower ones. That usually gives a simpler value, but a later one can be larger by your own measure, such as the length of a text or the size of a tree. If you need the smallest by that measure, compare them in `onFound` and keep the best one.

The search waits for `onFound`, so keep it short. If it throws, the search ends with that exception.

## Stop the search

Pass a `CancellationToken` to stop it from outside:

```csharp
var stop = new CancellationTokenSource(TimeSpan.FromMinutes(5));
var found = await Property.FindCounterexample(
    Strategy.Integers<int>(-1000, 1000),
    price => Math.Abs(RoundToFive(price) - price) <= 2,
    cancellationToken: stop.Token);
```

- If there is a counterexample by then, you get the smallest one so far, and its `IsFullyShrunk` is `false`.
- If there is none yet, the call throws an `OperationCanceledException`.
- An example that already runs isn't stopped. Pass the token to your own code too if one example takes long. If that example fails after the cancellation, it doesn't count, because the cancellation may be the reason.

With a [`TimeLimit`](../reference/settings.md#limit-the-time-of-a-test) in the settings, the search ends by itself. It then returns `null` if it found nothing, instead of throwing.

## Search on several threads

One search uses one thread. To use more, start several searches. Each has its own random seed, so they try different values:

```csharp
ConjectureSettings settings = new() { MaxExamples = int.MaxValue, TimeLimit = TimeSpan.FromMinutes(1) };

var searches = Enumerable.Range(0, Environment.ProcessorCount).Select(_ => Task.Run(() => Property.FindCounterexample(
    Strategy.Integers<int>(-1000, 1000),
    price => Math.Abs(RoundToFive(price) - price) <= 2,
    settings: settings)));

var all = await Task.WhenAll(searches);
var smallest = all.OfType<Counterexample<int>>().MinBy(found => Math.Abs(found.Value));
```

Don't set a `Seed` here, because then all of them try the same values. The assertion runs on several threads at once, so it must not change shared data.

To stop all searches when one finds something, share a `CancellationTokenSource` and cancel it in `onFound`. The search that found something returns it. The others throw an `OperationCanceledException`, so catch it in each search. Otherwise `Task.WhenAll` throws it, and you lose the result:

```csharp
var stop = new CancellationTokenSource();

var searches = Enumerable.Range(0, Environment.ProcessorCount).Select(_ => Task.Run(async () =>
{
    try
    {
        return await Property.FindCounterexample(
            Strategy.Integers<int>(-1000, 1000),
            price => Math.Abs(RoundToFive(price) - price) <= 2,
            onFound: _ => stop.Cancel(),
            settings: settings,
            cancellationToken: stop.Token);
    }
    catch (OperationCanceledException)
    {
        return null;  // Another search was first
    }
}));

var all = await Task.WhenAll(searches);
var first = all.FirstOrDefault(found => found is not null);
```

This also stops the shrinking, so the result can be large. To get a small one, give each search its own `CancellationTokenSource`, and cancel only those of the others in `onFound`.

## Limits

- It looks for one bug. `ReportMultipleBugs` and `ExplainFailures` do nothing.
- Shrinking stops after a minute. `IsFullyShrunk` is then `false`.
- The counterexample isn't saved for the next run.
- If the strategy itself throws, there is no value to return. The call then throws a `PropertyFailedException`.
- State machines, `Property.ForAllEqual` and the other methods of `Property` have no such version.

## See also

- [Reference: Test with a strategy](../reference/strategies.md#test-with-a-strategy)
- [How to reproduce a failure](reproduce-a-failure.md)
- [How shrinking works](../explanation/shrinking.md)
