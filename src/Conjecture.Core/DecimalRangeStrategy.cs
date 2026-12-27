// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using Conjecture.Internal;

namespace Conjecture;

/// <summary>
/// Generates decimals between two limits, with a random number of decimal places. A value is a number of steps away
/// from zero, or from the limit closest to zero, so shrinking makes it shorter and brings it closer to zero.
/// </summary>
internal sealed class DecimalRangeStrategy(decimal min, decimal max) : Strategy<decimal>
{
    private const int MaxScale = 28;

    private readonly record struct Constant(bool GoesDown, int Scale, ulong Count);

    private readonly decimal start = Math.Clamp(0m, min, max);

    internal override decimal Generate(ConjectureData data)
    {
        if (min == max)
        {
            return min;
        }

        return data.Experiment is { } experiment ? experiment.DrawNumber(data, NumberLine.Decimals, min, max, Draw) : Draw(data);
    }

    private decimal Draw(ConjectureData data)
    {
        var hasConstant = data.TryChooseConstant(this, static (strategy, constants) => strategy.FindConstants(constants), out var constant);
        var hasBothSides = min < start && max > start;
        var goesDown = hasBothSides ? data.NextInteger(0UL, 1UL, hasConstant ? constant.GoesDown ? 1UL : 0UL : null) == 1UL : max <= start;
        var end = goesDown ? min : max;
        var maxScale = MaxScaleTo(end);
        if (maxScale is null)
        {
            // Too many whole numbers to count in 64 bits, so take a part of the way.
            var part = data.NextInteger(0UL, ulong.MaxValue, (ulong?)EdgeCases.Number(data.EdgeCaseRandom, ulong.MaxValue, [0, ulong.MaxValue])) / (decimal)ulong.MaxValue;
            return Math.Clamp((start * (1 - part)) + (end * part), min, max);
        }

        var scale = (int)data.NextInteger(0UL, (ulong)maxScale.Value, hasConstant ? (ulong)constant.Scale : null);
        var step = new decimal(1, 0, 0, goesDown, (byte)scale);

        // One step too many reaches a limit that is between two steps.
        var steps = (ulong)Math.Ceiling(decimal.Abs(end - start) * PowerOfTen(scale));
        var chosen = hasConstant ? constant.Count : (ulong?)EdgeCases.Number(data.EdgeCaseRandom, steps, [0, 1, steps - 1, steps]);
        var count = data.NextInteger(0UL, steps, chosen);
        return count == steps ? end : start + (count * step);
    }

    private IEnumerable<Constant<Constant>> FindConstants(CodeConstants constants)
    {
        foreach ((var value, var depth) in constants.DecimalsAndIntegers)
        {
            var goesDown = value < start;
            var scale = Math.Max(value.Scale, start.Scale);
            if (value >= min && value <= max && MaxScaleTo(goesDown ? min : max) >= scale)
            {
                yield return new(new(goesDown, scale, (ulong)(decimal.Abs(value - start) * PowerOfTen(scale))), CodeConstants.IdOf(value), depth);
            }
        }
    }

    private int? MaxScaleTo(decimal end)
    {
        // Twice the last halves can be larger than what a decimal holds.
        if (decimal.Abs((end / 2) - (start / 2)) >= long.MaxValue / 2)
        {
            return null;
        }

        var distance = decimal.Abs(end - start);
        var scale = 0;
        while (scale < MaxScale && distance * PowerOfTen(scale) < long.MaxValue / 10)
        {
            scale++;
        }

        return scale;
    }

    private static decimal PowerOfTen(int exponent)
    {
        var power = 1m;
        for (var i = 0; i < exponent; i++)
        {
            power *= 10;
        }

        return power;
    }
}