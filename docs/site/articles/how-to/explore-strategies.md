# How to explore strategies interactively

You can print what a strategy generates, in any C# app. Add the package:

```bash
dotnet add package Conjecture.Core
```

Or in a [file-based app](https://learn.microsoft.com/en-us/dotnet/core/sdk/file-based-apps):

```csharp
#:package Conjecture.Core@*
```

`Preview` and the other methods on this page are in the namespace `Conjecture.Interactive`:

```csharp
using Conjecture;
using Conjecture.Interactive;
```

## Show some values

```csharp
Console.WriteLine(Strategy.Integers<int>(0, 100).Preview());
```

This shows 20 values. You can ask for up to 100, and set a seed to get the same ones each time:

```csharp
Console.WriteLine(Strategy.Strings(5, 20).Preview(count: 10, seed: 42));
```

`SampleTable` puts them in a table:

```csharp
Console.WriteLine(Strategy.Doubles(-1, 1).SampleTable(count: 5));
```

## Show a histogram

```csharp
Console.WriteLine(Strategy.Integers<int>(0, 1000).Histogram());
```

For values that aren't numbers, pass a function that returns one:

```csharp
Console.WriteLine(Strategy.Strings(0, 50).Histogram(s => s.Length));
```

It takes 1,000 values and has 20 bars. Change that with `sampleSize` and `bucketCount`.

## Show how a value shrinks

The function returns `true` when the value fails:

```csharp
ShrinkTraceResult<int> trace = Strategy.Integers<int>(0, 100_000).ShrinkTrace(seed: 42, x => x >= 1000);
Console.WriteLine(trace.Text);
```

`trace.Steps` has the steps as a list.

> [!NOTE]
> The first value for the seed must fail. Otherwise you get an `ArgumentException`.
