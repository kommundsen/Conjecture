// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

namespace Conjecture.Internal;

/// <summary>
/// Moves the values of a strategy near a moment that often breaks code, such as midnight. The limits of the strategy still hold.
/// </summary>
/// <param name="toUnits">Counts a value in units: ticks, or days for <see cref="DateOnly"/>.</param>
/// <param name="fromUnits">The value for a number of units.</param>
/// <param name="first">The first value of the type.</param>
/// <param name="last">The last value of the type.</param>
internal sealed class NearStrategies<T>(Func<T, long> toUnits, Func<long, T> fromUnits, T first, T last)
    where T : struct, IComparable<T>
{
    private readonly long typeMin = toUnits(first);
    private readonly long typeMax = toUnits(last);

    /// <summary>A strategy for values within <paramref name="reach"/> of a moment, or <see langword="null"/> if the limits of <paramref name="source"/> have none.</summary>
    /// <param name="source">Its limits hold. Without known limits, its values move to the closest moment.</param>
    /// <param name="findMoments">Finds the moments between two others, in order.</param>
    /// <param name="reach">How far from a moment the values can be.</param>
    /// <param name="usual">Where to look when <paramref name="source"/> has every value of the type. By default everywhere.</param>
    internal Strategy<T>? TryCreate(
        Strategy<T> source, Func<long, long, IReadOnlyList<long>> findMoments, long reach, (T First, T Last)? usual = null)
    {
        ArgumentNullException.ThrowIfNull(source);

        if (source.Limits is not { } limits)
        {
            var all = findMoments(typeMin - reach, typeMax + reach);
            return Strategy.Compose(ctx => Move(ctx, FindClosest(all, toUnits(ctx.Generate(source))), reach, typeMin, typeMax));
        }

        var min = toUnits(limits.Min);
        var max = toUnits(limits.Max);
        var (from, to) = usual is { } window && min == typeMin && max == typeMax
            ? (toUnits(window.First), toUnits(window.Last))
            : (min, max);
        var moments = findMoments(from - reach, to + reach);
        if (moments.Count == 0)
        {
            return null;
        }

        var choice = Strategy.Integers(0, moments.Count - 1);
        return Strategy.Compose(ctx => Move(ctx, moments[ctx.Generate(choice)], reach, min, max));
    }

    /// <inheritdoc cref="TryCreate"/>
    /// <exception cref="ArgumentException">Thrown when the limits of <paramref name="source"/> have no such moment.</exception>
    internal Strategy<T> Create(
        Strategy<T> source, string name, Func<long, long, IReadOnlyList<long>> findMoments, long reach, (T First, T Last)? usual = null)
    {
        return TryCreate(source, findMoments, reach, usual) ?? throw NothingNear(source, name);
    }

    internal static ArgumentException NothingNear(Strategy<T> source, string name)
    {
        return new($"No value from {source.Limits?.Min:O} to {source.Limits?.Max:O} is near {name}.", nameof(source));
    }

    private T Move(IGenerationContext context, long moment, long reach, long min, long max)
    {
        var distance = Strategy.Integers(Math.Max(-reach, min - moment), Math.Min(reach, max - moment));
        return fromUnits(moment + context.Generate(distance));
    }

    private static long FindClosest(IReadOnlyList<long> moments, long value)
    {
        var low = 0;
        var high = moments.Count - 1;
        while (low < high)
        {
            var middle = (low + high) / 2;
            if (moments[middle + 1] - value <= value - moments[middle])
            {
                low = middle + 1;
            }
            else
            {
                high = middle;
            }
        }

        return moments[low];
    }
}
