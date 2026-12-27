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

    private static readonly NumberLine<T> Line = NumberLine.FloatingPoint<T>(ToBits, FromBits);

    private readonly bool bounded;
    private readonly T min;
    private readonly T max;
    private readonly T[] edges;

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
            throw new ArgumentOutOfRangeException(nameof(min), $"min ({ValueDisplay.Format(min)}) must be less than or equal to max ({ValueDisplay.Format(max)}).");
        }

        bounded = true;
        this.min = min;
        this.max = max;
        edges = [min, max, .. Special.Where(value => value >= min && value <= max)];
    }

    internal override T Generate(ConjectureData data)
    {
        return data.Experiment is { } experiment ? experiment.DrawNumber(data, Line, min, max, Draw) : Draw(data);
    }

    private T Draw(ConjectureData data)
    {
        // The bits of the value are what shrinks. They grow with the size of a positive value, and 0 stands for zero.
        var chosen = data.TryChooseConstant(this, static (strategy, constants) => strategy.FindConstants(constants), out var constant)
            ? constant
            : NearEarlier(data) ?? Choose(data.EdgeCaseRandom) ?? (bounded && data.Random is { } random ? Between(random) : null);
        var value = Draw(data, chosen);
        return bounded ? MoveIntoLimits(value) : value;
    }

    private IEnumerable<Constant<T>> FindConstants(CodeConstants constants)
    {
        return constants.Doubles.Select(c => (Value: T.CreateSaturating(c.Key), Depth: c.Value))
            .Concat(constants.Integers.Select(c => (Value: T.CreateSaturating(c.Key), Depth: c.Value)))
            .Where(c => c.Value >= min && c.Value <= max)
            .Select(c => new Constant<T>(c.Value, ToBits(c.Value), c.Depth));
    }

    /// <summary>Sometimes a number that was drawn before, or one close to it.</summary>
    private T? NearEarlier(ConjectureData data)
    {
        (var kind, var maxBits) = Unsafe.SizeOf<T>() switch
        {
            sizeof(double) => (IRNodeKind.Float64, ulong.MaxValue),
            sizeof(float) => (IRNodeKind.Float32, uint.MaxValue),
            _ => (IRNodeKind.Integer, (ulong)ushort.MaxValue),
        };
        if (data.ChooseEarlier(kind, 0, maxBits) is not { } earlier)
        {
            return null;
        }

        var random = data.EdgeCaseRandom!;
        var value = FromBits(data.IRNodes[earlier].Value);
        value = random.Below(8) switch
        {
            < 4 => value,
            4 => T.BitIncrement(value),
            5 => T.BitDecrement(value),
            6 => value + T.One,
            _ => value - T.One,
        };
        return !bounded || (value >= min && value <= max) ? value : null;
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