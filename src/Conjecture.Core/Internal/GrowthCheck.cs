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

    /// <summary>How often to try to generate one item, when the filters of the strategy reject everything.</summary>
    private const int AttemptsPerItem = 100;

    /// <summary>How many of the most common items get a quick look on their own, to find the one that makes an input slow.</summary>
    private const int CommonItems = 100;

    /// <summary>How many inputs that repeat a few items get a quick look, besides the likely characters, how many get another one, and how many are measured.</summary>
    private const int RepeatsToScreen = 120;
    private const int RepeatsToScreenAgain = 20;
    private const int RepeatsToMeasure = 3;
    /// <summary>How many items to generate, to see which ones are common, and how many of those get a quick look.</summary>
    private const int ItemsToSee = 500;
    private const int CommonItemsToScreen = 40;

    /// <summary>How many inputs that repeat a common item between other ones get a quick look.</summary>
    private const int EnclosedToScreen = 120;

    /// <summary>Enough random draws to find almost every way, when there are fewer ways than quick looks.</summary>
    private const int DrawsForEach = 8;

    private const int MostRepeatedItems = 3;
    private const int MostRepeatedCharacters = 8;
    private const string RegexSymbols = @"\.$^{[(|)*+?";

    /// <summary>How many characters to generate, to see which ones of the code under test the strategy can give.</summary>
    private const int CharactersToSee = 2_000;

    private readonly SplittableRandom random = new(seed);
    private readonly string[] texts = constants is null ? [] : [.. constants.Strings.Keys.Where(text => text.Length > 0).Order(StringComparer.Ordinal)];
    private T[] likely = [];

    /// <summary>After this, no more kinds of input are tried. Only slow methods and busy machines get there.</summary>
    internal TimeSpan LongestSearch { get; init; } = TimeSpan.FromSeconds(10);

    /// <summary>Cuts items into pieces of about the same size, in their order.</summary>
    internal static IEnumerable<(int Size, T[] Piece)> Split(T[] input, int parts)
    {
        return Enumerable.Range(0, parts)
            .Select(i => input[(int)((long)input.Length * i / parts)..(int)((long)input.Length * (i + 1) / parts)])
            .Select(piece => (piece.Length, piece));
    }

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

            // Choosing the first ones takes most of the time, so they are measured even when it is up.
            .TakeWhile((_, i) => i < RepeatsToMeasure || Stopwatch.GetElapsedTime(started) < LongestSearch)
            .Select(shape => meter.MeasureTooFast(shape, cancellationToken))
            .FirstOrDefault(result => result is not null);
    }

    /// <summary>Looks for one item that is slow when it's repeated, which says more than a long input that has it.</summary>
    private GrowthResult<T[]>? FindSlowItem(GrowthResult<T[]> result, CancellationToken cancellationToken)
    {
        return MostCommon(result.Shape.Create(result.Points[^1].Size))
            .Take(CommonItems)
            .Select(item => Repeated(item))
            .OrderByDescending(shape => meter.Screen(shape, cancellationToken))
            .Take(RepeatsToMeasure)
            .Select(shape => meter.MeasureTooFast(shape, cancellationToken))
            .FirstOrDefault(repeated => repeated is not null);
    }

    private static string SampleOf(GrowthResult<T[]> result)
    {
        var items = result.Shape.Create(result.Points[^1].Size);
        return string.Join(", ", Enumerable.Range(0, ItemsInSample)
            .Select(i => ValueDisplay.Format(items[(int)((long)i * (items.Length - 1) / (ItemsInSample - 1))])));
    }

    private static InputShape<T[]> Repeated(params T[] items)
    {
        return new(
            $"{(items is [var item] ? ValueDisplay.Format(item) : ValueDisplay.Format(items))} repeated",
            size => [.. Enumerable.Range(0, size).Select(i => items[i % items.Length])]);
    }

    private static InputShape<T[]> Repeated(T[] first, T[] items, T[] last)
    {
        return new(
            $"{ValueDisplay.Format(first)}, then {ValueDisplay.Format(items)} repeated, then {ValueDisplay.Format(last)}",
            size => [.. first, .. Enumerable.Range(0, Math.Max(0, size - first.Length - last.Length)).Select(i => items[i % items.Length]), .. last]);
    }

    /// <summary>The items that appear more than once, the most common ones first.</summary>
    private static IEnumerable<T> MostCommon(IEnumerable<T> items)
    {
        return items.GroupBy(item => item)
            .Where(group => group.Skip(1).Any())
            .OrderByDescending(group => group.Count())
            .Select(group => group.Key);
    }

    /// <summary>
    /// Takes a quick look at long inputs that repeat a few items, and returns the slowest. In small inputs, a loop inside a loop is
    /// hard to tell from other work.
    /// </summary>
    private IEnumerable<InputShape<T[]>> FindSlowestRepeats(CancellationToken cancellationToken)
    {
        T[] common = [.. MostCommon(Enumerable.Range(0, ItemsToSee).Select(_ => Generate())).Take(CommonItemsToScreen)];

        // Each likely character on its own comes first, and the most common items, because one is often enough, as the < of an HTML tag.
        return likely.OrderBy(_ => random.NextUInt64())
            .Take(RepeatsToScreen)
            .Concat(common)
            .Select(item => Repeated(item))
            .Concat(StartsOfPatterns().Take(RepeatsToScreen).Select(Repeated))
            .Concat(Enumerable.Range(0, RepeatsToScreen).Select(_ => Repeated(PartOfText() ?? RandomItems(1 + random.Below(MostRepeatedItems)))))
            .Concat(Enclosed(common))
            .Select(shape => (Shape: shape, Growth: meter.Screen(shape, cancellationToken)))
            .OrderByDescending(screened => screened.Growth)
            .DistinctBy(screened => screened.Shape.Description)
            .Take(RepeatsToScreenAgain)
            .Select(screened => screened.Shape)

            // The first ones ran before .NET had optimized the code, so their times say less.
            .OrderByDescending(shape => meter.Screen(shape, cancellationToken))
            .Take(RepeatsToMeasure);
    }

    /// <summary>
    /// Common items that are repeated between other ones. A method that trims its text only gets a long run of spaces when something
    /// is before and after it, and the item right before it can matter too, such as a line break. That takes two items before the run,
    /// because the line break would be trimmed as well.
    /// </summary>
    private IEnumerable<InputShape<T[]>> Enclosed(T[] common)
    {
        // With few items there are few ways, so repeats would leave some of them out.
        return Enumerable.Range(0, common.Length < 2 ? 0 : EnclosedToScreen * DrawsForEach)
            .Select(i => (First: Any(), Second: Any(), Item: common[i % common.Length], Last: Any()))
            .Distinct()
            .Take(EnclosedToScreen)
            .Select(way => Repeated([way.First, way.Second], [way.Item], [way.Last]));

        T Any()
        {
            return common[random.Below(common.Length)];
        }
    }

    /// <summary>
    /// The plain characters at the start of each string in the code under test, such as <c>&lt;!--</c> of <c>&lt;!--.*?--&gt;</c>: a regex
    /// is often slow when it finds the start again and again, and never the end. Those that the strategy can't give are left out.
    /// </summary>
    private IEnumerable<T[]> StartsOfPatterns()
    {
        return likely.Length == 0 ? [] : texts
            .Select(text => text.AsSpan().IndexOfAny(RegexSymbols) is >= 0 and var end ? text[..end] : text)
            .Where(start => start.Length > 1 && start.All(character => likely.Contains((T)(object)character)))
            .Distinct()
            .OrderBy(_ => random.NextUInt64())
            .Select(start => start.Take(MostRepeatedCharacters).Select(character => (T)(object)character).ToArray());
    }

    /// <summary>
    /// A part of a string in the code under test, such as a word in the middle of a pattern. Returns <see langword="null"/> half of
    /// the time, and when the strategy can't give it.
    /// </summary>
    private T[]? PartOfText()
    {
        if (likely.Length == 0 || random.Below(2) == 0)
        {
            return null;
        }

        var text = texts[random.Below(texts.Length)];
        var start = random.Below(text.Length);
        var length = 1 + random.Below(Math.Min(MostRepeatedCharacters, text.Length - start));
        T[] part = [.. text.Substring(start, length).Select(character => (T)(object)character)];
        return part.All(likely.Contains) ? part : null;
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
        foreach (var shape in FindSlowestRepeats(cancellationToken))
        {
            yield return shape;
        }

        foreach (var found in FindSlowest(cancellationToken))
        {
            // The start and the end stay, because a regex only tries everything when the end doesn't match.
            var length = 1 + random.Below(2);
            var start = random.Below(found.Length - length);
            T[] first = found[..start];
            T[] repeated = found[start..(start + length)];
            T[] last = found[(start + length)..];
            yield return Repeated(first, repeated, last);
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
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                return items.Generate(ConjectureData.ForGeneration(random.Split(), constants));
            }
            catch (UnsatisfiedAssumptionException ex)
            {
                // An input needs many items, so one that can't be found must not end the search.
                if (attempt == AttemptsPerItem)
                {
                    throw new ConjectureException($"The strategy found no value. {ex.Message}", ex);
                }
            }
        }
    }

    /// <summary>
    /// The characters of the strings in the code under test, such as a pattern. A regex is only slow for a text that has them.
    /// Those that the strategy never gives are left out.
    /// </summary>
    private T[] FindLikelyCharacters()
    {
        return typeof(T) == typeof(char) && texts.Length > 0
            ? [.. Enumerable.Range(0, CharactersToSee)
                .Select(_ => Generate())
                .Distinct()
                .Where(item => texts.Any(text => text.Contains((char)(object)item!)))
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