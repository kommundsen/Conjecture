// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

namespace Conjecture.Internal;

/// <summary>A kind of input that can have any size, such as sorted items.</summary>
internal sealed record InputShape<T>(string Description, Func<int, T[]> Create);

/// <summary>How the time grows for one kind of input.</summary>
/// <param name="Shape">The kind of input.</param>
/// <param name="Power">1 when twice the items take twice as long, 2 when they take four times as long.</param>
/// <param name="IsExplosive">Whether a few more items already multiply the time.</param>
/// <param name="Points">Sizes, and the time in nanoseconds of each.</param>
internal sealed record GrowthResult<T>(InputShape<T> Shape, double Power, bool IsExplosive, IReadOnlyList<(int Size, double Nanoseconds)> Points);

/// <summary>
/// Looks for a kind of input that makes a method slow. Searches small inputs for the most expensive ones, makes those longer by
/// repeating a part, and measures how the time grows.
/// </summary>
/// <param name="items">Makes one item.</param>
/// <param name="method">The method to measure. It gets a new array each time.</param>
/// <param name="limit">The highest power that is fine.</param>
/// <param name="seed">Makes the inputs repeatable. The times still differ.</param>
/// <param name="constants">Values from the code under test, which slow inputs often contain.</param>
internal sealed class GrowthCheck<T>(Strategy<T> items, Action<T[]> method, double limit, ulong seed, CodeConstants? constants = null)
{
    private const int SmallSize = 12;
    private const int Candidates = 150;
    private const int Finalists = 6;
    private const int MostItems = 65_536;

    /// <summary>The large input is compared with this many small ones that have as many items together.</summary>
    private const int MostParts = 64;
    private const int FewestItemsInPart = 16;

    private const int FewestRounds = 3;
    private const int MostRounds = 12;

    /// <summary>Nobody writes a polynomial like this on purpose, so the time is exponential.</summary>
    private const double ExplosivePower = 5;

    private const double LongEnough = 5_000_000;
    private const double Noticeable = 10_000;

    /// <summary>How many characters to generate, to see which ones of the code under test the strategy can give.</summary>
    private const int CharactersToSee = 2_000;

    private readonly SplittableRandom random = new(seed);
    private T[] likely = [];

    /// <summary>Returns the first kind of input whose time grows faster than the limit, or <see langword="null"/> if none does.</summary>
    internal GrowthResult<T>? FindTooFast(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        likely = FindLikelyCharacters();
        WarmUp();
        foreach (var shape in FindShapes(cancellationToken))
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (Measure(shape, cancellationToken) is { } result && (result.IsExplosive || result.Power > limit))
            {
                return result;
            }
        }

        return null;
    }

    /// <summary>The runtime compiles a method again after 30 calls, in the background, which would make later runs faster.</summary>
    private void WarmUp()
    {
        var input = RandomItems(SmallSize);
        for (var round = 0; round < 3; round++)
        {
            for (var i = 0; i < 40; i++)
            {
                RunMethod([.. input], input);
            }

            Thread.Sleep(50);
        }
    }

    private IEnumerable<InputShape<T>> FindShapes(CancellationToken cancellationToken)
    {
        yield return new("random items", RandomItems);
        if (typeof(IComparable<T>).IsAssignableFrom(typeof(T)))
        {
            yield return new("sorted items", size => [.. RandomItems(size).Order()]);
            yield return new("items sorted backwards", size => [.. RandomItems(size).OrderDescending()]);
        }

        var same = NewItem();
        yield return new($"{ValueDisplay.Format(same)} repeated", size => [.. Enumerable.Repeat(same, size)]);

        foreach (var found in FindSlowest(cancellationToken))
        {
            // The start and the end stay, because a regex only tries everything when the end doesn't match.
            var length = 1 + random.Below(2);
            var start = random.Below(found.Length - length);
            T[] first = found[..start];
            T[] repeated = found[start..(start + length)];
            T[] last = found[(start + length)..];
            yield return new(
                $"{ValueDisplay.Format(first)}, then {ValueDisplay.Format(repeated)} repeated, then {ValueDisplay.Format(last)}",
                size => [.. first, .. Enumerable.Range(0, Math.Max(0, size - first.Length - last.Length)).Select(i => repeated[i % length]), .. last]);
        }
    }

    private List<T[]> FindSlowest(CancellationToken cancellationToken)
    {
        List<(T[] Items, double Nanoseconds)> slowest = [];
        for (var i = 0; i < Candidates; i++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var candidate = slowest.Count > 0 && i % 2 == 0 ? Change(slowest[random.Below(slowest.Count)].Items) : MostlyEqualItems();
            slowest.Add((candidate, LowestTime([candidate], 3)));
            slowest = [.. slowest.OrderByDescending(s => s.Nanoseconds).Take(Finalists)];
        }

        return [.. slowest.Select(s => s.Items)];
    }

    private T NewItem()
    {
        return likely.Length > 0 && random.Below(2) == 0 ? likely[random.Below(likely.Length)] : Generate();
    }

    private T Generate()
    {
        return items.Generate(ConjectureData.ForGeneration(random.Split(), constants));
    }

    /// <summary>
    /// The characters of the strings in the code under test, such as a pattern. A regex is only slow for a text that has them.
    /// Those that the strategy never gives are left out.
    /// </summary>
    private T[] FindLikelyCharacters()
    {
        return typeof(T) == typeof(char) && constants is { Strings.Count: > 0 }
            ? [.. Enumerable.Range(0, CharactersToSee)
                .Select(_ => Generate())
                .Distinct()
                .Where(item => constants.Strings.Keys.Any(text => text.Contains((char)(object)item!)))
                .Order()]
            : [];
    }

    private T[] RandomItems(int size)
    {
        return [.. Enumerable.Range(0, size).Select(_ => NewItem())];
    }

    private T[] MostlyEqualItems()
    {
        var different = RandomItems(1 + random.Below(4));
        var repeated = different[random.Below(different.Length)];
        return [.. Enumerable.Range(0, SmallSize).Select(_ => random.Below(3) == 0 ? different[random.Below(different.Length)] : repeated)];
    }

    private T[] Change(T[] input)
    {
        T[] changed = [.. input];
        changed[random.Below(changed.Length)] = random.Below(2) == 0 ? NewItem() : changed[random.Below(changed.Length)];
        return changed;
    }

    private GrowthResult<T> Measure(InputShape<T> shape, CancellationToken cancellationToken)
    {
        List<(int Size, double Nanoseconds)> points = [];
        var size = SmallSize;
        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();
            points.Add((size, LowestTime([shape.Create(size)], 3)));
            if (points.Count > 2 && points[^1].Nanoseconds > Noticeable && IsExplosiveAt(points, points.Count - 1) && IsExplosiveAt(points, points.Count - 2))
            {
                // Measured again, because one slow moment must not fail a test.
                var again = points.TakeLast(3).Select(p => (p.Size, LowestTime([shape.Create(p.Size)], 5))).ToList();
                if (IsExplosiveAt(again, 1) && IsExplosiveAt(again, 2))
                {
                    return new(shape, double.PositiveInfinity, true, again);
                }
            }

            if (points[^1].Nanoseconds > LongEnough || size == MostItems)
            {
                break;
            }

            size = Math.Min(MostItems, size + NextStep(points));
        }

        return new(shape, PowerAt(shape, size, cancellationToken), false, points);
    }

    /// <summary>Goes up in steps that make a run take at most about eight times as long, because a run can't be stopped.</summary>
    private static int NextStep(List<(int Size, double Nanoseconds)> points)
    {
        var last = points[^1];
        if (last.Size < 40 || points.Count < 2)
        {
            return 2;
        }

        var rate = Math.Log(last.Nanoseconds / points[^2].Nanoseconds) / (last.Size - points[^2].Size);
        return rate <= 0 ? last.Size : (int)Math.Clamp(Math.Log(8) / rate, 1, last.Size);
    }

    private static bool IsExplosiveAt(IReadOnlyList<(int Size, double Nanoseconds)> points, int index)
    {
        var small = points[index - 1];
        var large = points[index];
        return Math.Log(large.Nanoseconds / small.Nanoseconds) / Math.Log((double)large.Size / small.Size) > ExplosivePower;
    }

    /// <summary>
    /// Compares a large input with small ones that have as many items together. Both take about equally long when the time is
    /// linear, so a busy machine slows both down. The lowest time of the large one counts, and the middle one of the small ones:
    /// that can hide a slow method now and then, but it doesn't fail a good one.
    /// </summary>
    private double PowerAt(InputShape<T> shape, int size, CancellationToken cancellationToken)
    {
        var parts = Math.Clamp(size / FewestItemsInPart, 2, MostParts);
        var large = shape.Create(size);
        T[][] small = [.. Enumerable.Range(0, parts).Select(_ => shape.Create(size / parts))];
        List<double> smallTimes = [];
        var largeTime = double.MaxValue;
        double power;
        do
        {
            cancellationToken.ThrowIfCancellationRequested();
            smallTimes.Add(TimeOf(small));
            largeTime = Math.Min(largeTime, TimeOf([large]));
            power = 1 + (Math.Log(largeTime / smallTimes.Order().ElementAt(smallTimes.Count / 2)) / Math.Log(parts));
        }
        while (smallTimes.Count < FewestRounds || (power > limit && smallTimes.Count < MostRounds));

        return power;
    }

    private double LowestTime(T[][] inputs, int runs)
    {
        return Enumerable.Range(0, runs).Min(_ => TimeOf(inputs));
    }

    private double TimeOf(T[][] inputs)
    {
        T[][] copies = [.. inputs.Select(input => (T[])[.. input])];
        var started = ThreadClock.Nanoseconds;
        for (var i = 0; i < copies.Length; i++)
        {
            RunMethod(copies[i], inputs[i]);
        }

        return Math.Max(1, ThreadClock.Nanoseconds - started);
    }

    private void RunMethod(T[] copy, T[] input)
    {
        try
        {
            method(copy);
        }
        catch (Exception e)
        {
            // The method may have changed its copy.
            throw new RunFailedException(input.Length, ValueDisplay.Format(input), e);
        }
    }
}

/// <summary>The method under test threw an exception, so its time says nothing.</summary>
internal sealed class RunFailedException(int size, string input, Exception failure) : Exception(failure.Message, failure)
{
    internal int Size => size;

    internal string Input => input;
}