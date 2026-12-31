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

`found.Exception` is what the assertion threw. As with `Property.ForAll`, the assertion can throw or return `false`, and it can be async.

## Use the smallest one so far

Shrinking can take a while when each example is slow. `onFound` gets the first counterexample as soon as it is found, and then each smaller one:

```csharp
var found = await Property.FindCounterexample(
    Strategy.Integers<int>(-1000, 1000),
    price => Math.Abs(RoundToFive(price) - price) <= 2,
    onFound: smaller => Console.WriteLine($"So far: {smaller.Value}"));
```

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
