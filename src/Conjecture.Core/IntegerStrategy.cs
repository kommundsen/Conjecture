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

    private readonly T min;
    private readonly UInt128 range;

    // How far the range reaches below and above zero. Both are zero when it doesn't have zero inside.
    private readonly UInt128 below;
    private readonly UInt128 above;
    private readonly UInt128[] edges;
    private ConstantPool<UInt128>? constants;

    internal IntegerStrategy(T min, T max)
    {
        this.min = min;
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

        var start = data.NodeCount;
        if (data.TakeForcedNumber() is { } forced)
        {
            return data.NoteNumber(T.CreateTruncating(forced), forced, start);
        }

        // The number is what shrinks. 0 is the simplest value: zero if it is inside the range, and the minimum otherwise.
        var number = DrawNumber(data, ChooseConstant(data) ?? EdgeCases.Number(data.EdgeCaseRandom, range, edges));
        var value = below > 0 ? AroundZero(number) : min + T.CreateTruncating(number);
        return data.NoteNumber(value, T.Zero.GetByteCount() < 16 ? Int128.CreateTruncating(value) : null, start);
    }

    private UInt128? ChooseConstant(ConjectureData data)
    {
        if (data.Constants is not { } all || data.EdgeCaseRandom is not { } random)
        {
            return null;
        }

        if (constants?.Source != all)
        {
            constants = new(all, all.Integers.SelectMany(c => new[] { c.Key, c.Key - 1, c.Key + 1 }.Where(IsInside).Select(i => (ToNumber(T.CreateTruncating(i)), c.Value))));
        }

        return constants.TryChoose(random, out var constant) ? constant : null;
    }

    private bool IsInside(Int128 value)
    {
        return Int128.CreateSaturating(min) <= value && value <= Int128.CreateSaturating(min + T.CreateTruncating(range));
    }

    private UInt128 ToNumber(T value)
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