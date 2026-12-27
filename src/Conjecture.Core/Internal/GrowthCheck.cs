// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Diagnostics;

namespace Conjecture.Internal;

/// <summary>
/// Looks for a kind of input that makes a method slow. Searches small inputs for the most expensive ones, makes those longer by
/// repeating a part, and measures how the time grows.
/// </summary>
/// <param name="items">Makes one item.</param>
/// <param name="meter">Measures the method.</param>
/// <param name="seed">Makes the inputs repeatable. The times still differ.</param>
/// <param name="constants">Values from the code under test, which slow inputs often contain.</param>
internal sealed class GrowthCheck<T>(Strategy<T> items, GrowthMeter<T[]> meter, ulong seed, CodeConstants? constants = null)
{
    private const int SmallSize = GrowthMeter<T[]>.SmallestSize;
    private const int Candidates = 150;
    private const int Finalists = 6;

    private const int ItemsInSample = 8;

    /// <summary>How many of the most common items are tried on their own, to find the one that makes an input slow.</summary>
    private const int CommonItems = 3;

    /// <summary>How many characters to generate, to see which ones of the code under test the strategy can give.</summary>
    private const int CharactersToSee = 2_000;

    /// <summary>After this, no more kinds of input are tried. Only slow methods and busy machines get there.</summary>
    private static readonly TimeSpan LongestSearch = TimeSpan.FromSeconds(10);

    private readonly SplittableRandom random = new(seed);
    private T[] likely = [];

    /// <summary>Returns the first kind of input whose time grows faster than the limit, or <see langword="null"/> if none does.</summary>
    internal GrowthResult<T[]>? FindTooFast(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        likely = FindLikelyCharacters();
        meter.WarmUp(SmallSize, RandomItems(SmallSize));
        var started = Stopwatch.GetTimestamp();
        InputShape<T[]> randomItems = new("random items", RandomItems);
        if (meter.MeasureTooFast(randomItems, cancellationToken) is { } always)
        {
            return always with { Sample = SampleOf(always) };
        }

        foreach (var shape in FindOrderedShapes())
        {
            if (meter.MeasureTooFast(shape, cancellationToken) is { } ordered)
            {
                // The random items were close to the limit then, or the code was still slow for another reason.
                if (meter.MeasureTooFast(randomItems, cancellationToken) is { } any)
                {
                    return any with { Sample = SampleOf(any) };
                }

                // Sorting puts equal items next to each other, and that can be the reason instead of the order.
                return FindSlowItem(ordered, cancellationToken) ?? ordered with { Sample = SampleOf(ordered) };
            }
        }

        return FindRepeatedShapes(cancellationToken)
            .TakeWhile(_ => Stopwatch.GetElapsedTime(started) < LongestSearch)
            .Select(shape => meter.MeasureTooFast(shape, cancellationToken))
            .FirstOrDefault(result => result is not null);
    }

    /// <summary>Looks for one item that is slow when it's repeated, which says more than a long input that has it.</summary>
    private GrowthResult<T[]>? FindSlowItem(GrowthResult<T[]> result, CancellationToken cancellationToken)
    {
        return result.Shape.Create(result.Points[^1].Size)
            .GroupBy(item => item)
            .Where(group => group.Skip(1).Any())
            .OrderByDescending(group => group.Count())
            .Take(CommonItems)
            .Select(group => meter.MeasureTooFast(Repeated(group.Key), cancellationToken))
            .FirstOrDefault(repeated => repeated is not null);
    }

    private static string SampleOf(GrowthResult<T[]> result)
    {
        var items = result.Shape.Create(result.Points[^1].Size);
        return string.Join(", ", Enumerable.Range(0, ItemsInSample)
            .Select(i => ValueDisplay.Format(items[(int)((long)i * (items.Length - 1) / (ItemsInSample - 1))])));
    }

    private static InputShape<T[]> Repeated(T item)
    {
        return new($"{ValueDisplay.Format(item)} repeated", size => [.. Enumerable.Repeat(item, size)]);
    }

    private IEnumerable<InputShape<T[]>> FindOrderedShapes()
    {
        if (typeof(IComparable<T>).IsAssignableFrom(typeof(T)))
        {
            yield return new("sorted items", size => [.. RandomItems(size).Order()]);
            yield return new("items sorted backwards", size => [.. RandomItems(size).OrderDescending()]);
        }
    }

    private IEnumerable<InputShape<T[]>> FindRepeatedShapes(CancellationToken cancellationToken)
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
            slowest.Add((candidate, meter.LowestTime(candidate, SmallSize, 3)));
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
}