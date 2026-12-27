// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

// Derived from the Python Hypothesis library.
// Original copyright: Copyright (c) 2013-present, David R. MacIver and contributors.

using System.Numerics;

using Conjecture.Internal;

namespace Conjecture;

internal sealed class IntegerStrategy<T> : Strategy<T> where T : IBinaryInteger<T>
{
    private static readonly NumberLine<T> Line = NumberLine.Integers<T>();

    private readonly T min;
    private readonly T max;
    private readonly UInt128 range;

    private readonly ZeroFirst<T> numbers;
    private readonly UInt128[] edges;
    private Func<long, ulong?>? toNumber;

    internal IntegerStrategy(T min, T max)
    {
        this.min = min;
        this.max = max;
        numbers = new(min, max);
        range = numbers.Last;
        edges = numbers.HasBothSides
            ? [0, 1, 2, numbers.ToNumber(min), numbers.ToNumber(min + T.One), numbers.ToNumber(max), numbers.ToNumber(max - T.One)]
            : [0, 1, range - (range > 0 ? 1u : 0u), range];
    }

    internal override T Generate(ConjectureData data)
    {
        if (range == 0)
        {
            return min;
        }

        return data.Experiment is { } experiment ? experiment.DrawNumber(data, Line, min, max, Draw) : Draw(data);
    }

    private T Draw(ConjectureData data)
    {
        // The number is what shrinks. 0 is the simplest value: zero if it is inside the range, and the minimum otherwise.
        var chosen = range >= EdgeCases.SmallRange && data.TryChooseConstant(this, static (strategy, constants) => strategy.FindConstants(constants), out var constant)
            ? constant
            : (range <= ulong.MaxValue ? EdgeCases.NearEarlier(data, (ulong)range, numbers.HasBothSides, Line.Units, toNumber ??= ToNumber) : null)
                ?? EdgeCases.Number(data.EdgeCaseRandom, range, edges);
        var value = numbers.FromNumber(DrawNumber(data, chosen));
        if (range <= ulong.MaxValue && value <= T.CreateSaturating(long.MaxValue) && value >= T.CreateSaturating(long.MinValue))
        {
            data.NoteNumber(DrawnKind.Count, long.CreateTruncating(value));
        }

        return value;
    }

    private ulong? ToNumber(long value)
    {
        var number = T.CreateTruncating(value);
        return long.CreateTruncating(number) == value && number >= min && number <= max ? (ulong)numbers.ToNumber(number) : null;
    }

    /// <summary>The numbers in the code and the ones next to them, since many bugs are off by one.</summary>
    private IEnumerable<Constant<UInt128>> FindConstants(CodeConstants constants)
    {
        foreach ((var constant, var depth) in constants.Integers)
        {
            // A large unsigned number is negative in compiled code.
            Int128 number = constant < 0 && !T.IsNegative(T.Zero - T.One) ? (Int128)(ZeroFirst<T>.ToUnsigned(T.CreateTruncating(constant)) & ulong.MaxValue) : constant;
            for (var near = number - 1; near <= number + 1; near++)
            {
                if (near >= Int128.CreateSaturating(min) && near <= Int128.CreateSaturating(max))
                {
                    yield return new(numbers.ToNumber(T.CreateChecked(near)), (ulong)(near & ulong.MaxValue), depth);
                }
            }
        }
    }

    private UInt128 DrawNumber(ConjectureData data, UInt128? chosen)
    {
        var rangeHigh = (ulong)(range >> 64);
        var rangeLow = (ulong)(range & ulong.MaxValue);
        var chosenLow = chosen is { } c ? (ulong)(c & ulong.MaxValue) : (ulong?)null;
        if (rangeHigh == 0)
        {
            return data.NextInteger(0UL, rangeLow, chosenLow);
        }

        var high = data.NextInteger(0UL, rangeHigh, (ulong?)(chosen >> 64));
        var maxLow = high < rangeHigh ? ulong.MaxValue : rangeLow;
        var low = data.NextInteger(0UL, maxLow, chosenLow <= maxLow ? chosenLow : null);
        return new(high, low);
    }
}