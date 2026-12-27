// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Diagnostics;

namespace Conjecture.Internal;

/// <summary>A way to make an input of any size: a start, a part that is repeated, and an end.</summary>
internal sealed record Shape<T>(string Name, Func<int, T[]> Create);

/// <summary>
/// How the cost of a method grows with the size of its input: 1 when twice the size costs twice as much, 2 when it costs four times
/// as much. <paramref name="IsExplosive"/> when a few more items already multiply the cost.
/// </summary>
internal sealed record GrowthResult<T>(double TimePower, double BytePower, bool IsExplosive, Shape<T> Shape, int Size, TimeSpan TimeAtSize, int Runs, TimeSpan SearchTime);

/// <summary>
/// Prototype. Looks for the kind of input that makes a method slow. Small inputs are searched for the most expensive ones,
/// and each of those is made longer by repeating a part of it, until the growth of the cost is clear.
/// </summary>
/// <param name="items">Makes the items of an input.</param>
/// <param name="method">The method to measure.</param>
/// <param name="seed">Makes the search repeatable, apart from the times.</param>
/// <param name="likely">Items that the code compares with, such as the characters of a regular expression.</param>
internal sealed class GrowthCheck<T>(Strategy<T> items, Action<T[]> method, ulong seed, params T[] likely)
{
    private const int SmallSize = 12;
    private const int Candidates = 150;
    private const int Finalists = 6;
    private const int MostItems = 50_000;

    private static readonly TimeSpan LongestRun = TimeSpan.FromMilliseconds(20);

    private readonly SplittableRandom random = new(seed);
    private readonly long started = Stopwatch.GetTimestamp();
    private int runs;

    private readonly record struct Cost(double Nanoseconds, double Bytes);

    internal GrowthResult<T> Run()
    {
        WarmUp();
        List<GrowthResult<T>> results = [.. FindShapes().Select(Measure)];
        var worst = results.MaxBy(r => (r.IsExplosive, r.TimePower))!;

        // One slow moment of the computer must not decide, so the worst one is measured again.
        var again = Measure(worst.Shape);
        var confirmed = again.TimePower < worst.TimePower ? again : worst;
        return confirmed with
        {
            IsExplosive = worst.IsExplosive && again.IsExplosive,
            BytePower = results.Max(r => r.BytePower),
            Runs = runs,
            SearchTime = Stopwatch.GetElapsedTime(started),
        };
    }

    private void WarmUp()
    {
        // The runtime compiles a method again after 30 calls, in the background.
        var input = RandomItems(SmallSize);
        for (var round = 0; round < 3; round++)
        {
            for (var i = 0; i < 40; i++)
            {
                method([.. input]);
            }

            Thread.Sleep(60);
        }
    }

    private IEnumerable<Shape<T>> FindShapes()
    {
        yield return new("random items", RandomItems);
        if (typeof(IComparable<T>).IsAssignableFrom(typeof(T)))
        {
            yield return new("sorted items", size => [.. RandomItems(size).Order()]);
            yield return new("items sorted backwards", size => [.. RandomItems(size).OrderDescending()]);
        }

        List<(T[] Items, double Nanoseconds)> best = [];
        for (var i = 0; i < Candidates; i++)
        {
            var candidate = best.Count > 0 && i % 2 == 0 ? Change(best[random.Below(best.Count)].Items) : RandomShape();
            var cost = CostOf(candidate, 3);
            best.Add((candidate, cost.Nanoseconds));
            best = [.. best.OrderByDescending(b => b.Nanoseconds).Take(Finalists)];
        }

        var same = random.Split();
        yield return new("the same item", size => [.. Enumerable.Repeat(NewItem(same), size)]);
        foreach ((var found, _) in best)
        {
            // A part in the middle is repeated. The start and the end stay, since a mismatch at the end is what makes a pattern go back.
            var length = 1 + random.Below(2);
            var start = random.Below(found.Length - length);
            var end = start + length;
            yield return new(
                $"{ValueDisplay.Format(found[..start])}, then {ValueDisplay.Format(found[start..end])} repeated, then {ValueDisplay.Format(found[end..])}",
                size => [.. found[..start], .. Enumerable.Range(0, Math.Max(0, size - found.Length + length)).Select(i => found[start + (i % length)]), .. found[end..]]);
        }
    }

    private T NewItem(IRandom source)
    {
        return likely.Length > 0 && source.Below(2) == 0
            ? likely[source.Below(likely.Length)]
            : items.Generate(ConjectureData.ForGeneration(source));
    }

    private T[] RandomItems(int size)
    {
        return [.. Enumerable.Range(0, size).Select(_ => NewItem(random.Split()))];
    }

    /// <summary>A few different items in a row of equal ones, which is what slow inputs often look like.</summary>
    private T[] RandomShape()
    {
        var different = RandomItems(1 + random.Below(4));
        var repeated = different[random.Below(different.Length)];
        return [.. Enumerable.Range(0, SmallSize).Select(i => random.Below(3) == 0 ? different[random.Below(different.Length)] : repeated)];
    }

    private T[] Change(T[] input)
    {
        T[] changed = [.. input];
        changed[random.Below(changed.Length)] = random.Below(2) == 0 ? NewItem(random.Split()) : changed[random.Below(changed.Length)];
        return changed;
    }

    private GrowthResult<T> Measure(Shape<T> shape)
    {
        List<(int Size, Cost Cost)> points = [];
        double size = SmallSize;
        var isExplosive = false;
        while (size <= MostItems)
        {
            var input = shape.Create((int)size);
            var cost = CostOf(input, 5);
            if (points.Count > 1)
            {
                var steps = PowerOf(points[^1], (input.Length, cost), c => c.Nanoseconds);
                var earlier = PowerOf(points[^2], points[^1], c => c.Nanoseconds);

                // A power above 5 at sizes this small, twice in a row, is not a polynomial that anyone writes on purpose.
                isExplosive = steps > 5 && earlier > 5 && cost.Nanoseconds > 10_000;
            }

            points.Add((input.Length, cost));
            if (isExplosive || cost.Nanoseconds > LongestRun.TotalNanoseconds)
            {
                break;
            }

            // Small steps while it is unknown how fast the cost grows, because a run can't be stopped.
            size = size < 40 ? size + 2 : size * 2;
        }

        // Only the larger sizes show the growth. At small ones the fixed costs count more.
        var last = points[^1];
        var first = points.FindLast(p => p.Size * 8 <= last.Size) is { Size: > 0 } far ? far : points[Math.Max(0, points.Count - 5)];
        return new(PowerOf(first, last, c => c.Nanoseconds), PowerOf(first, last, c => c.Bytes), isExplosive, shape, last.Size, TimeSpan.FromMicroseconds(last.Cost.Nanoseconds / 1000), 0, default);
    }

    private static double PowerOf((int Size, Cost Cost) small, (int Size, Cost Cost) large, Func<Cost, double> value)
    {
        return small.Size == large.Size ? 0
            : Math.Log(Math.Max(1, value(large.Cost)) / Math.Max(1, value(small.Cost))) / Math.Log((double)large.Size / small.Size);
    }

    /// <summary>The lowest cost of several runs. The rest is work of the computer and not of the method.</summary>
    private Cost CostOf(T[] input, int repeats)
    {
        Cost lowest = new(double.MaxValue, double.MaxValue);
        for (var i = 0; i < repeats; i++)
        {
            runs++;
            T[] copy = [.. input];
            var bytes = GC.GetAllocatedBytesForCurrentThread();
            var start = Stopwatch.GetTimestamp();
            method(copy);
            var ticks = Stopwatch.GetTimestamp() - start;
            var nanoseconds = ticks * (1e9 / Stopwatch.Frequency);
            lowest = new(Math.Min(lowest.Nanoseconds, nanoseconds), Math.Min(lowest.Bytes, GC.GetAllocatedBytesForCurrentThread() - bytes));
            if (nanoseconds > LongestRun.TotalNanoseconds)
            {
                break;
            }
        }

        return lowest;
    }
}