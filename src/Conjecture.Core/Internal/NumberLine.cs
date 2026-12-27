// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Numerics;

namespace Conjecture.Internal;

internal enum NumberKind
{
    /// <summary>Whole numbers, where the last value that passes says nothing more than the first one that fails.</summary>
    Whole,

    /// <summary>Numbers with fractions, where the value next to a limit is hard to read.</summary>
    Fraction,

    /// <summary>Dates and times.</summary>
    Moment,
}

/// <summary>Gives each value of a type a position, so that a limit between two values can be searched for.</summary>
/// <param name="Kind">How to describe a limit.</param>
/// <param name="PositionOf">The position of a value. <see langword="null"/> when the value has no place in the order.</param>
/// <param name="At">The value at a position, or one close to it when the type can't be that exact.</param>
/// <param name="Units">Steps that people like to use for a limit, from large to small. The last one is 1.</param>
/// <param name="StepAt">The distance from a position to the next value.</param>
internal sealed record NumberLine<T>(
    NumberKind Kind,
    Func<T, BigInteger?> PositionOf,
    Func<BigInteger, T> At,
    IReadOnlyList<BigInteger> Units,
    Func<BigInteger, BigInteger> StepAt);

internal static class NumberLine
{
    private const int MaxDecimalScale = 28;

    private static readonly BigInteger DecimalLimit = BigInteger.One << 96;
    private static readonly BigInteger[] One = [1];

    /// <summary>Whole seconds and longer come first, because a limit is rarely more exact.</summary>
    internal static IReadOnlyList<BigInteger> TimeUnits { get; } =
    [
        TimeSpan.TicksPerDay, TimeSpan.TicksPerHour, TimeSpan.TicksPerMinute, TimeSpan.TicksPerSecond,
        TimeSpan.TicksPerMillisecond, TimeSpan.TicksPerMicrosecond, 1,
    ];

    /// <summary>A decimal is counted in steps of its smallest value, which has 28 decimal places.</summary>
    internal static NumberLine<decimal> Decimals { get; } = new(
        NumberKind.Fraction,
        PositionOf,
        DecimalAt,
        [.. Enumerable.Range(0, MaxDecimalScale + 1).Select(i => BigInteger.Pow(10, MaxDecimalScale - i))],
        DecimalStepAt);

    internal static NumberLine<BigInteger> BigIntegers { get; } = Integers<BigInteger>();

    internal static NumberLine<T> Integers<T>()
        where T : IBinaryInteger<T>
    {
        return new(NumberKind.Whole, value => BigInteger.CreateChecked(value), T.CreateChecked, One, _ => 1);
    }

    /// <summary>Types that count in days or ticks.</summary>
    internal static NumberLine<T> Ticks<T>(NumberKind kind, IReadOnlyList<BigInteger> units, Func<T, long> toTicks, Func<long, T> fromTicks)
    {
        return new(kind, value => toTicks(value), position => fromTicks((long)position), units, _ => 1);
    }

    /// <summary>
    /// The bits of a positive number grow with the number, so they are its position. A negative number has the bits of the
    /// positive one and a sign.
    /// </summary>
    internal static NumberLine<T> FloatingPoint<T>(Func<T, ulong> toBits, Func<ulong, T> fromBits)
        where T : IBinaryFloatingPointIeee754<T>
    {
        return new(
            NumberKind.Fraction,
            value => T.IsNaN(value) ? null : T.IsNegative(value) ? -(BigInteger)toBits(-value) : toBits(value),
            position => position.Sign < 0 ? -fromBits((ulong)-position) : fromBits((ulong)position),
            One,
            _ => 1);
    }

    private static BigInteger? PositionOf(decimal value)
    {
        var bits = decimal.GetBits(value);
        var digits = ((BigInteger)(uint)bits[2] << 64) | ((BigInteger)(uint)bits[1] << 32) | (uint)bits[0];
        var position = digits * BigInteger.Pow(10, MaxDecimalScale - value.Scale);
        return decimal.IsNegative(value) ? -position : position;
    }

    private static decimal DecimalAt(BigInteger position)
    {
        var digits = BigInteger.Abs(position);
        var scale = MaxDecimalScale;
        while (scale > 0 && (digits >= DecimalLimit || digits % 10 == 0))
        {
            digits /= 10;
            scale--;
        }

        return new(
            unchecked((int)(uint)(digits & uint.MaxValue)),
            unchecked((int)(uint)((digits >> 32) & uint.MaxValue)),
            unchecked((int)(uint)(digits >> 64)),
            position.Sign < 0,
            (byte)scale);
    }

    private static BigInteger DecimalStepAt(BigInteger position)
    {
        var digits = BigInteger.Abs(position);
        var step = BigInteger.One;
        while (digits / step >= DecimalLimit - 1)
        {
            step *= 10;
        }

        return step;
    }
}
