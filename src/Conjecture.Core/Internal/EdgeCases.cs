// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Numerics;

namespace Conjecture.Internal;

/// <summary>
/// Chooses the values that break code more often than others. A strategy asks for one before it draws, and draws at
/// random when it gets <see langword="null"/>. What was chosen is recorded like any other value, so shrinking and
/// replaying don't know about it.
/// </summary>
internal static class EdgeCases
{
    // A small range is covered without help.
    internal const int SmallRange = 16;

    /// <summary>
    /// Chooses a number from 0 to <paramref name="range"/>: one of <paramref name="edges"/>, a number near a power of two,
    /// or a small number. About half of the time it leaves the choice to chance.
    /// </summary>
    internal static UInt128? Number(IRandom? random, UInt128 range, ReadOnlySpan<UInt128> edges)
    {
        if (random is null || range < SmallRange)
        {
            return null;
        }

        UInt128? number = random.Below(16) switch
        {
            < 4 => edges[random.Below(edges.Length)],
            < 7 => SmallNumber(random, range),
            7 => NearPowerOfTwo(random, range),
            _ => null,
        };
        return number <= range ? number : null;
    }

    /// <summary>Chooses the size of something that holds from 0 to <paramref name="range"/> more items than it must.</summary>
    internal static ulong? Size(IRandom? random, ulong range)
    {
        return (ulong?)Number(random, range, [0, 1, 2, range]);
    }

    /// <summary>A number with a random count of bits, so that small ones are as likely as large ones.</summary>
    internal static UInt128 SmallNumber(IRandom random, UInt128 range)
    {
        var bits = 1 + random.Below(BitLength(range));
        return new UInt128(random.NextUInt64(), random.NextUInt64()) >> (128 - bits);
    }

    // Strategies number values 0, -1, 1, -2, 2, ... so these cover a power of two and its neighbors on both sides of zero.
    private static UInt128 NearPowerOfTwo(IRandom random, UInt128 range)
    {
        return (UInt128.One << random.Below(BitLength(range))) + (UInt128)random.Below(6) - 3;
    }

    private static int BitLength(UInt128 value)
    {
        return 128 - (int)UInt128.LeadingZeroCount(value);
    }

    internal static int Below(this IRandom random, int count)
    {
        return (int)PrngAdapter.NextUInt64(random, (ulong)count - 1);
    }
}