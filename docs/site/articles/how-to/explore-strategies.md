# How to explore strategies interactively

See what a strategy generates, in any C# application or file-based app. The methods are in the namespace `Conjecture.Interactive`, so they don't show up in normal tests.

## Install

```bash
dotnet add package Conjecture.Core
```

Or in a [file-based app](https://learn.microsoft.com/en-us/dotnet/core/sdk/file-based-apps):

```csharp
#:package Conjecture.Core@*
```

Then add the namespaces:

```csharp
using Conjecture.Core;
using Conjecture.Interactive;
```

## Preview sample values

Call `.Preview()` on any strategy to see a comma-separated list of samples:

```csharp
Console.WriteLine(Strategy.Integers<int>(0, 100).Preview());
```

Pass `count` (default 20, max 100) and `seed` for reproducibility:

```csharp
Console.WriteLine(Strategy.Strings(5, 20).Preview(count: 10, seed: 42));
```

## Show an indexed sample table

`.SampleTable()` renders a two-column index/value text table:

```csharp
Console.WriteLine(Strategy.Doubles(-1, 1).SampleTable(count: 5));
```

## Plot a distribution histogram

`.Histogram()` returns a text bar chart. Works on any `IConvertible` strategy:

```csharp
Console.WriteLine(Strategy.Integers<int>(0, 1000).Histogram());
```

Use the `selector` overload for non-numeric strategies:

```csharp
Console.WriteLine(Strategy.Strings(0, 50).Histogram(s => s.Length));
```

Tweak `sampleSize` (default 1000) and `bucketCount` (default 20) for resolution.

## Trace a shrink sequence

`.ShrinkTrace()` shows step by step how a failing value shrinks. The function returns `true` when the value fails:

```csharp
ShrinkTraceResult<int> trace = Strategy.Integers<int>(0, 100_000).ShrinkTrace(seed: 42, x => x >= 1000);
Console.WriteLine(trace.Text);
```

The result is a `ShrinkTraceResult<T>` with `.Steps` (list of `ShrinkStep<T>`) and `.Text` (rendered table).

> [!NOTE]
> The value generated from the given seed must fail, otherwise `ArgumentException` is thrown.
