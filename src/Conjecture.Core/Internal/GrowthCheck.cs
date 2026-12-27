// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Diagnostics;

namespace Conjecture.Internal;

/// <summary>A kind of input that can have any size, such as sorted items.</summary>
internal sealed record InputShape<T>(string Description, Func<int, T[]> Create);

/// <summary>How the time grows for one kind of input.</summary>
/// <param name="Shape">The kind of input.</param>
/// <param name="Power">1 when twice the items take twice as long, 2 when they take four times as long.</param>
/// <param name="IsExplosive">Whether a few more items already multiply the time.</param>
/// <param name="Points">Sizes, and the time in nanoseconds of each.</param>
internal sealed record GrowthResult<T>(InputShape<T> Shape, double Power, bool IsExplosive, IReadOnlyList<(int Size, double Nanoseconds)> Points)
{
    /// <summary>A few items of the largest input, in their order, when the description doesn't name them.</summary>
    internal string? Sample { get; init; }
}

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

    private const int ItemsInSample = 8;

    /// <summary>How many of the most common items are tried on their own, to find the one that makes an input slow.</summary>
    private const int CommonItems = 3;

    private const int FewestRounds = 3;
    private const int MostRounds = 12;

    /// <summary>How many of the last rounds count for the small inputs. Earlier ones can be slower, because .NET optimizes code while it runs.</summary>
    private const int RecentRounds = 5;

    /// <summary>
    /// How close to the limit a power must be to try larger inputs. Work that is done once for each item hides a slow part in
    /// small ones.
    /// </summary>
    private const double Suspicious = 0.3;

    /// <summary>Nobody writes a polynomial like this on purpose, so the time is exponential.</summary>
    private const double ExplosivePower = 5;

    private const double LongEnough = 20_000_000;
    private const double LongEnoughToStop = 125_000_000;
    private const double LongestComparison = 1_500_000_000;
    private const double Noticeable = 10_000;

    /// <summary>How many characters to generate, to see which ones of the code under test the strategy can give.</summary>
    private const int CharactersToSee = 2_000;

    /// <summary>After this, no more kinds of input are tried. Only slow methods and busy machines get there.</summary>
    private static readonly TimeSpan LongestSearch = TimeSpan.FromSeconds(10);

    private readonly SplittableRandom random = new(seed);
    private T[] likely = [];

    /// <summary>Returns the first kind of input whose time grows faster than the limit, or <see langword="null"/> if none does.</summary>
    internal GrowthResult<T>? FindTooFast(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        likely = FindLikelyCharacters();
        WarmUp();
        var started = Stopwatch.GetTimestamp();
        InputShape<T> randomItems = new("random items", RandomItems);
        if (MeasureTooFast(randomItems, cancellationToken) is { } always)
        {
            return always with { Sample = SampleOf(always) };
        }

        foreach (var shape in FindOrderedShapes())
        {
            if (MeasureTooFast(shape, cancellationToken) is { } ordered)
            {
                // The random items were close to the limit then, or the code was still slow for another reason.
                if (MeasureTooFast(randomItems, cancellationToken) is { } any)
                {
                    return any with { Sample = SampleOf(any) };
                }

                // Sorting puts equal items next to each other, and that can be the reason instead of the order.
                return FindSlowItem(ordered, cancellationToken) ?? ordered with { Sample = SampleOf(ordered) };
            }
        }

        return FindRepeatedShapes(cancellationToken)
            .TakeWhile(_ => Stopwatch.GetElapsedTime(started) < LongestSearch)
            .Select(shape => MeasureTooFast(shape, cancellationToken))
            .FirstOrDefault(result => result is not null);
    }

    private GrowthResult<T>? MeasureTooFast(InputShape<T> shape, CancellationToken cancellationToken)
    {
        var result = Measure(shape, cancellationToken);
        return result.IsExplosive || result.Power > limit ? result : null;
    }

    /// <summary>Looks for one item that is slow when it's repeated, which says more than a long input that has it.</summary>
    private GrowthResult<T>? FindSlowItem(GrowthResult<T> result, CancellationToken cancellationToken)
    {
        return result.Shape.Create(result.Points[^1].Size)
            .GroupBy(item => item)
            .Where(group => group.Skip(1).Any())
            .OrderByDescending(group => group.Count())
            .Take(CommonItems)
            .Select(group => MeasureTooFast(Repeated(group.Key), cancellationToken))
            .FirstOrDefault(repeated => repeated is not null);
    }

    private static string SampleOf(GrowthResult<T> result)
    {
        var items = result.Shape.Create(result.Points[^1].Size);
        return string.Join(", ", Enumerable.Range(0, ItemsInSample)
            .Select(i => ValueDisplay.Format(items[(int)((long)i * (items.Length - 1) / (ItemsInSample - 1))])));
    }

    private static InputShape<T> Repeated(T item)
    {
        return new($"{ValueDisplay.Format(item)} repeated", size => [.. Enumerable.Repeat(item, size)]);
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

            // The runtime waits until no new code has started for 100 ms.
            Thread.Sleep(110);
        }
    }

    private IEnumerable<InputShape<T>> FindOrderedShapes()
    {
        if (typeof(IComparable<T>).IsAssignableFrom(typeof(T)))
        {
            yield return new("sorted items", size => [.. RandomItems(size).Order()]);
            yield return new("items sorted backwards", size => [.. RandomItems(size).OrderDescending()]);
        }
    }

    private IEnumerable<InputShape<T>> FindRepeatedShapes(CancellationToken cancellationToken)
    {
        yield return Repeated(NewItem());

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

        var power = PowerAt(shape, size, cancellationToken, out var time);
        while (power > limit - Suspicious && power <= limit && size < MostItems && time < LongEnoughToStop)
        {
            size = Math.Min(MostItems, size * 2);
            power = PowerAt(shape, size, cancellationToken, out time);
            points.Add((size, time));
        }

        return new(shape, power, false, points);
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
    private double PowerAt(InputShape<T> shape, int size, CancellationToken cancellationToken, out double largeTime)
    {
        var parts = Math.Clamp(size / FewestItemsInPart, 2, MostParts);
        var large = shape.Create(size);
        T[][] small = [.. Enumerable.Range(0, parts).Select(_ => shape.Create(size / parts))];
        List<double> smallTimes = [];
        var total = 0.0;
        largeTime = double.MaxValue;
        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var time = TimeOf([large]);
            smallTimes.Add(TimeOf(small));
            total += time + smallTimes[^1];
            largeTime = Math.Min(largeTime, time);
            double[] recent = [.. smallTimes.TakeLast(RecentRounds).Order()];
            var middle = recent[recent.Length / 2];
            var power = 1 + (Math.Log(largeTime / middle) / Math.Log(parts));

            // A slow method can still look fast while the small inputs get faster.
            var isSettled = smallTimes[^1] > middle * 0.9;
            var isEnough = (power <= limit && isSettled) || (total > LongestComparison && smallTimes.Count >= RecentRounds);
            if (smallTimes.Count == MostRounds || (smallTimes.Count >= FewestRounds && isEnough))
            {
                return power;
            }
        }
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