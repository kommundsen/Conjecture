// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

// Derived from the Python Hypothesis library.
// Original copyright: Copyright (c) 2013-present, David R. MacIver and contributors.

using System.Numerics;

using Conjecture.Core.Internal;

namespace Conjecture.Core;

internal sealed class IntegerStrategy<T>(T min, T max) : Strategy<T> where T : IBinaryInteger<T>
{
    // True when T is a 128-bit type: T.CreateTruncating(UInt128.MaxValue) differs from
    // T.CreateTruncating(ulong.MaxValue) only for types wider than 64 bits.
    private static readonly bool Is128Bit =
        T.CreateTruncating(UInt128.MaxValue) != T.CreateTruncating(ulong.MaxValue);

    internal override T Generate(ConjectureData data)
    {
        if (min == max)
        {
            return min;
        }

        // Unsigned span of [min, max]. For signed full-range types the subtraction
        // wraps in two's-complement, yielding the correct unsigned width.
        var range = max - min;

        // Use an interleaved-around-zero encoding only when zero is strictly
        // inside [min, max] (both negative and positive values are reachable).
        // This drives the shrinker toward 0. For all-positive or all-negative
        // ranges, min + raw is used so raw = 0 maps to min (the shrinker target).
        var useInterleaved = T.IsNegative(min) && T.IsPositive(max);

        var raw = DrawRaw(data, range);

        return useInterleaved
            ? InterleavedDecodeAroundZero(raw)
            : min + raw;
    }

    private static T DrawRaw(ConjectureData data, T range)
    {
        if (Is128Bit)
        {
            var rangeHigh = range >>> 64;
            if (rangeHigh != T.Zero)
            {
                var highMask = T.CreateTruncating(ulong.MaxValue);
                return Draw128(data, rangeHigh, range & highMask);
            }
        }

        var raw = data.NextInteger(0UL, ulong.CreateTruncating(range));
        return T.CreateTruncating(raw);
    }

    // Draws uniformly from [0, rangeHigh * 2^64 + rangeLow] using two IR nodes.
    private static T Draw128(ConjectureData data, T rangeHigh, T rangeLow)
    {
        var highUl = ulong.CreateTruncating(rangeHigh);
        var lowUl = ulong.CreateTruncating(rangeLow);

        var drawnHigh = data.NextInteger(0UL, highUl);

        var drawnLow = drawnHigh < highUl
            ? data.NextInteger(0UL, ulong.MaxValue)
            : data.NextInteger(0UL, lowUl);

        return (T.CreateTruncating(drawnHigh) << 64) | T.CreateTruncating(drawnLow);
    }

    private T InterleavedDecodeAroundZero(T raw)
    {
        if (raw == T.Zero)
        {
            return T.Zero;
        }

        var step = (raw + T.One) >>> 1;
        var goNegative = T.IsOddInteger(raw);

        if (goNegative)
        {
            var candidate = T.Zero - step;
            var stepsBelow = T.Zero - min;
            return candidate >= min ? candidate : T.Zero + (step - stepsBelow);
        }

        var positiveCandidate = T.Zero + step;
        return positiveCandidate <= max ? positiveCandidate : T.Zero - (step - max);
    }
}