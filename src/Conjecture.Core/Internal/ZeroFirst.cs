// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Numerics;

namespace Conjecture.Internal;

/// <summary>
/// Numbers the values of a range from the simplest up, because the number is what shrinks. With zero inside the range that is
/// 0, -1, 1, -2, 2, ... and goes on with the longer side when the shorter one ends. Otherwise it starts at the minimum.
/// </summary>
internal readonly struct ZeroFirst<T>
    where T : IBinaryInteger<T>
{
    private static readonly UInt128 Mask = UInt128.MaxValue >> (128 - (T.Zero.GetByteCount() * 8));

    private readonly T min;

    // How far the range reaches below and above zero. Both are zero when it doesn't have zero inside.
    private readonly UInt128 below;
    private readonly UInt128 above;

    internal ZeroFirst(T min, T max)
    {
        this.min = min;
        Last = ToUnsigned(max - min);
        if (T.IsNegative(min) && T.IsPositive(max))
        {
            below = ToUnsigned(T.Zero - min);
            above = ToUnsigned(max);
        }
    }

    /// <summary>The number of the last value. The first one is 0.</summary>
    internal UInt128 Last { get; }

    internal bool HasBothSides => below > 0;

    internal UInt128 ToNumber(T value)
    {
        return below == 0 ? ToUnsigned(value - min)
            : T.IsNegative(value) ? ToNumber(ToUnsigned(T.Zero - value), isNegative: true)
            : ToNumber(ToUnsigned(value), isNegative: false);
    }

    internal T FromNumber(UInt128 number)
    {
        if (below == 0)
        {
            return min + T.CreateTruncating(number);
        }

        var shorter = UInt128.Min(below, above);
        var isPaired = number <= shorter * 2;
        var distance = isPaired ? (number + 1) / 2 : number - shorter;
        var isNegative = isPaired ? UInt128.IsOddInteger(number) : below > above;
        var value = T.CreateTruncating(distance);
        return isNegative ? T.Zero - value : value;
    }

    internal static UInt128 ToUnsigned(T value)
    {
        return UInt128.CreateTruncating(value) & Mask;
    }

    private UInt128 ToNumber(UInt128 distance, bool isNegative)
    {
        var shorter = UInt128.Min(below, above);
        return distance > shorter ? distance + shorter
            : distance == 0 ? 0
            : (distance * 2) - (isNegative ? 1u : 0u);
    }
}