// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

// Derived from the Python Hypothesis library.
// Original copyright: Copyright (c) 2013-present, David R. MacIver and contributors.

using System.Numerics;

using Conjecture.Internal;

namespace Conjecture;

internal sealed class IntegerStrategy<T> : Strategy<T> where T : IBinaryInteger<T>
{
    private static readonly UInt128 Mask = UInt128.MaxValue >> (128 - (T.Zero.GetByteCount() * 8));

    private static readonly NumberLine<T> Line = NumberLine.Integers<T>();

    private readonly T min;
    private readonly T max;
    private readonly UInt128 range;

    // How far the range reaches below and above zero. Both are zero when it doesn't have zero inside.
    private readonly UInt128 below;
    private readonly UInt128 above;
    private readonly UInt128[] edges;

    internal IntegerStrategy(T min, T max)
    {
        this.min = min;
        this.max = max;
        range = ToUnsigned(max - min);
        if (T.IsNegative(min) && T.IsPositive(max))
        {
            below = ToUnsigned(T.Zero - min);
            above = ToUnsigned(max);
        }

        edges = below > 0
            ? [0, 1, 2, NumberOf(below, negative: true), NumberOf(below - 1, negative: true), NumberOf(above, negative: false), NumberOf(above - 1, negative: false)]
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
            : EdgeCases.Number(data.EdgeCaseRandom, range, edges);
        var number = DrawNumber(data, chosen);
        return below > 0 ? AroundZero(number) : min + T.CreateTruncating(number);
    }

    /// <summary>The numbers in the code and the ones next to them, since many bugs are off by one.</summary>
    private IEnumerable<Constant<UInt128>> FindConstants(CodeConstants constants)
    {
        foreach ((var constant, var depth) in constants.Integers)
        {
            // A large unsigned number is negative in compiled code.
            Int128 number = constant < 0 && !T.IsNegative(T.Zero - T.One) ? (Int128)(ToUnsigned(T.CreateTruncating(constant)) & ulong.MaxValue) : constant;
            for (var near = number - 1; near <= number + 1; near++)
            {
                if (near >= Int128.CreateSaturating(min) && near <= Int128.CreateSaturating(max))
                {
                    yield return new(NumberOf(T.CreateChecked(near)), (ulong)(near & ulong.MaxValue), depth);
                }
            }
        }
    }

    private UInt128 NumberOf(T value)
    {
        return below == 0 ? ToUnsigned(value - min)
            : T.IsNegative(value) ? NumberOf(ToUnsigned(T.Zero - value), negative: true)
            : NumberOf(ToUnsigned(value), negative: false);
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

    /// <summary>Numbers the values 0, -1, 1, -2, 2, ... and goes on with the longer side when the shorter one ends.</summary>
    private T AroundZero(UInt128 number)
    {
        var shorter = UInt128.Min(below, above);
        var isPaired = number <= shorter * 2;
        var distance = isPaired ? (number + 1) / 2 : number - shorter;
        var isNegative = isPaired ? UInt128.IsOddInteger(number) : below > above;
        var value = T.CreateTruncating(distance);
        return isNegative ? T.Zero - value : value;
    }

    private UInt128 NumberOf(UInt128 distance, bool negative)
    {
        var shorter = UInt128.Min(below, above);
        return distance > shorter ? distance + shorter
            : distance == 0 ? 0
            : (distance * 2) - (negative ? 1u : 0u);
    }

    private static UInt128 ToUnsigned(T value)
    {
        return UInt128.CreateTruncating(value) & Mask;
    }
}