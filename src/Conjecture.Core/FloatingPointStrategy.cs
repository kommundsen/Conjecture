// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

// Derived from the Python Hypothesis library.
// Original copyright: Copyright (c) 2013-present, David R. MacIver and contributors.

using System.Numerics;
using System.Runtime.CompilerServices;

using Conjecture.Internal;

namespace Conjecture;

internal sealed class FloatingPointStrategy<T> : Strategy<T>
    where T : struct, IBinaryFloatingPointIeee754<T>, IMinMaxValue<T>
{
    private static readonly T[] Special =
    [
        T.NaN,
        T.PositiveInfinity,
        T.NegativeInfinity,
        T.Zero,
        T.NegativeZero,
        T.One,
        T.NegativeOne,
        T.MaxValue,
        T.MinValue,
        T.Epsilon,
        -T.Epsilon,
        T.CreateChecked(0.1),
    ];

    private static readonly int[] Divisors = [1, 1, 2, 4, 10, 100];

    private readonly bool bounded;
    private readonly T min;
    private readonly T max;
    private readonly T[] edges;
    private ConstantPool<T>? constants;

    internal FloatingPointStrategy()
    {
        min = T.NegativeInfinity;
        max = T.PositiveInfinity;
        edges = Special;
    }

    internal FloatingPointStrategy(T min, T max)
    {
        if (T.IsNaN(min) || T.IsNaN(max))
        {
            throw new ArgumentException("The limits must be numbers.", T.IsNaN(min) ? nameof(min) : nameof(max));
        }

        if (max < min)
        {
            throw new ArgumentException($"max ({max}) must be >= min ({min}).", nameof(max));
        }

        bounded = true;
        this.min = min;
        this.max = max;
        edges = [min, max, .. Special.Where(value => value >= min && value <= max)];
    }

    internal override T Generate(ConjectureData data)
    {
        var start = data.NodeCount;
        if (data.TakeForcedNumber() is { } forced)
        {
            return data.NoteNumber(At(forced), forced, start);
        }

        // The bits of the value are what shrinks. They grow with the size of a positive value, and 0 stands for zero.
        var chosen = ChooseConstant(data) ?? Choose(data.EdgeCaseRandom) ?? (bounded && data.Random is { } random ? Between(random) : null);
        var value = Draw(data, chosen);
        value = bounded ? MoveIntoLimits(value) : value;
        return data.NoteNumber(value, T.IsNaN(value) ? null : PositionOf(value), start);
    }

    private T? ChooseConstant(ConjectureData data)
    {
        if (data.Constants is not { } all || data.EdgeCaseRandom is not { } random)
        {
            return null;
        }

        if (constants?.Source != all)
        {
            constants = new(all, all.Doubles.Select(c => (T.CreateSaturating(c.Key), c.Value)).Concat(all.Integers.Select(c => (T.CreateSaturating(c.Key), c.Value))).Where(c => c.Item1 >= min && c.Item1 <= max));
        }

        return constants.TryChoose(random, out var constant) ? constant : null;
    }

    // The bits of a positive number grow with the number, and a negative number has the bits of the positive one and a sign.
    private static Int128 PositionOf(T value)
    {
        var bits = (Int128)ToBits(T.Abs(value));
        return T.IsNegative(value) ? -bits : bits;
    }

    private static T At(Int128 position)
    {
        var value = FromBits((ulong)Int128.Abs(position));
        return position < 0 ? -value : value;
    }

    private T? Choose(IRandom? random)
    {
        if (random is null)
        {
            return null;
        }

        switch (random.Below(16))
        {
            case < 4:
                return edges[random.Below(edges.Length)];
            case < 7:
                // A whole number or a short fraction, like people write them.
                var number = T.CreateSaturating((ulong)EdgeCases.SmallNumber(random, uint.MaxValue)) / T.CreateChecked(Divisors[random.Below(Divisors.Length)]);
                var signed = random.Below(2) == 0 ? number : -number;
                return signed >= min && signed <= max ? signed : null;
            default:
                return null;
        }
    }

    private T Between(IRandom random)
    {
        var fraction = T.CreateChecked(random.NextUInt64() / (double)ulong.MaxValue);
        var value = (min * (T.One - fraction)) + (max * fraction);

        // A limit that is infinite leaves no even spread, so any bits will do.
        return T.IsFinite(value) ? value : FromBits(random.NextUInt64());
    }

    private T MoveIntoLimits(T value)
    {
        return T.IsNaN(value) ? min : T.Clamp(value, min, max);
    }

    private static T Draw(ConjectureData data, T? chosen)
    {
        var bits = chosen is { } value ? ToBits(value) : (ulong?)null;
        return FromBits(Unsafe.SizeOf<T>() switch
        {
            sizeof(double) => data.NextFloat64(0UL, ulong.MaxValue, bits),
            sizeof(float) => data.NextFloat32(0UL, uint.MaxValue, bits),
            sizeof(ushort) => data.NextInteger(0UL, ushort.MaxValue, bits),
            _ => throw new NotSupportedException($"FloatingPointStrategy does not support {typeof(T).Name} (size={Unsafe.SizeOf<T>()})."),
        });
    }

    private static T FromBits(ulong bits)
    {
        return Unsafe.SizeOf<T>() switch
        {
            sizeof(double) => Unsafe.BitCast<ulong, T>(bits),
            sizeof(float) => Unsafe.BitCast<uint, T>((uint)bits),
            _ => Unsafe.BitCast<ushort, T>((ushort)bits),
        };
    }

    private static ulong ToBits(T value)
    {
        return Unsafe.SizeOf<T>() switch
        {
            sizeof(double) => Unsafe.BitCast<T, ulong>(value),
            sizeof(float) => Unsafe.BitCast<T, uint>(value),
            _ => Unsafe.BitCast<T, ushort>(value),
        };
    }
}