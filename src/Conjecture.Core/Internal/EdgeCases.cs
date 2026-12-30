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

    // How many units a value can be away from an earlier one that it is close to.
    private const int MaxSteps = 63;

    // What an integer next to a time can count.
    private static readonly long[] CountedUnits = [TimeSpan.TicksPerMinute, TimeSpan.TicksPerMinute, TimeSpan.TicksPerHour, TimeSpan.TicksPerDay, TimeSpan.TicksPerSecond];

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

    /// <summary>
    /// Sometimes chooses a number close to one that was drawn before with the same limits, because random values are almost
    /// never equal or next to each other when they can be far apart. Some bugs need that, such as ones with overlapping periods.
    /// </summary>
    /// <param name="data">The example, with the numbers that were drawn before.</param>
    /// <param name="last">The last number. The first one is 0.</param>
    /// <param name="hasBothSides">Whether the numbers stand for 0, -1, 1, -2, 2, ... as in <see cref="ZeroFirst{T}"/>.</param>
    /// <param name="units">Steps between values that people use, such as an hour for a time. The last one is 1.</param>
    /// <param name="toNumber">The number that stands for a value, or <see langword="null"/> if the value is outside of the limits.</param>
    internal static ulong? NearEarlier(ConjectureData data, ulong last, bool hasBothSides, IReadOnlyList<BigInteger> units, Func<long, ulong?> toNumber)
    {
        if (last < SmallRange || data.ChooseEarlier(IRNodeKind.Integer, 0, last) is not { } earlier)
        {
            return null;
        }

        var random = data.EdgeCaseRandom!;
        var number = data.IRNodes[earlier].Value;
        var choice = random.Below(16);
        if (choice < 5)
        {
            return number;
        }

        if (choice >= 11 && data.ChooseEnd(earlier, random) is { } end)
        {
            return toNumber(end);
        }

        // The number next to it stands for the same distance from zero on the other side.
        var isOpposite = hasBothSides && choice == 5;
        var distance = isOpposite ? 1
            : (UInt128)units[random.Below(units.Count)] * (1 + SmallNumber(random, MaxSteps)) * (hasBothSides ? 2u : 1u);
        var isUp = isOpposite ? ulong.IsOddInteger(number) : random.Below(2) == 0;
        return isUp ? distance <= last - number ? number + (ulong)distance : null
            : distance <= number ? number - (ulong)distance
            : null;
    }

    /// <summary>
    /// The end of a period, where the next one can start: <paramref name="start"/> and <paramref name="other"/> together, or
    /// <paramref name="other"/> if that is a later moment. <see langword="null"/> if they don't make a period.
    /// </summary>
    internal static long? EndOf(IRandom random, DrawnNumber start, DrawnNumber other)
    {
        var isLater = other.Kind == start.Kind && other.Value > start.Value;
        var length = (start.Kind, other.Kind) switch
        {
            // Two integers can be a start and an end, or a start and a length.
            (DrawnKind.Count, DrawnKind.Count) when !isLater || random.Below(2) == 0 => (long?)other.Value,
            (DrawnKind.Day, DrawnKind.Count) or (DrawnKind.Moment, DrawnKind.Duration) or (DrawnKind.Duration, DrawnKind.Duration) => other.Value,
            (DrawnKind.Moment or DrawnKind.Duration, DrawnKind.Count) => Multiply(other.Value, CountedUnits[random.Below(CountedUnits.Length)]),
            _ => null,
        };
        if (length is null)
        {
            return isLater ? other.Value : null;
        }

        if (length <= 0)
        {
            return null;
        }

        // Other bugs need a value inside of the period, or a gap or an overlap of one day.
        var distance = random.Below(8) switch
        {
            < 2 => Int128.Clamp((Int128)SmallNumber(random, (ulong)length.Value), 1, length.Value),
            2 when start.Kind is DrawnKind.Count or DrawnKind.Day => length.Value + (random.Below(2) == 0 ? 1 : -1),
            _ => length.Value,
        };
        var end = start.Value + distance;
        return end <= long.MaxValue ? (long)end : null;
    }

    private static long? Multiply(long count, long unit)
    {
        return count > 0 && count <= long.MaxValue / unit ? count * unit : null;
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