// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Numerics;

using Conjecture.Internal;

namespace Conjecture;

internal sealed class BigIntegerStrategy : Strategy<BigInteger>
{
    private readonly BigInteger min;
    private readonly BigInteger max;
    private readonly BigInteger range;

    // The range in parts of 64 bits, with the most significant part first.
    private readonly ulong[] rangeParts;
    private readonly BigInteger[] edges;

    internal BigIntegerStrategy(BigInteger min, BigInteger max)
    {
        if (min > max)
        {
            throw new ArgumentOutOfRangeException(nameof(min), $"min ({ValueDisplay.Format(min)}) must be less than or equal to max ({ValueDisplay.Format(max)}).");
        }

        this.min = min;
        this.max = max;
        range = max - min;
        rangeParts = Split(range, (range.GetByteCount(isUnsigned: true) + 7) / 8);
        edges = HasZeroInside
            ? [0, 1, 2, NumberOf(min), NumberOf(min + 1), NumberOf(max), NumberOf(max - 1)]
            : [0, 1, range - 1, range];
    }

    private bool HasZeroInside => min.Sign < 0 && max.Sign > 0;

    internal override BigInteger Generate(ConjectureData data)
    {
        if (range.IsZero)
        {
            return min;
        }

        return data.Experiment is { } experiment ? experiment.DrawNumber(data, NumberLine.BigIntegers, min, max, Draw) : Draw(data);
    }

    private BigInteger Draw(ConjectureData data)
    {
        // The number is what shrinks. 0 is the value closest to zero.
        var number = DrawNumber(data, data.TryChooseConstant(this, static (strategy, constants) => strategy.FindConstants(constants), out var constant) ? constant : ChooseNumber(data.EdgeCaseRandom));
        return HasZeroInside ? AroundZero(number)
            : max.Sign < 0 ? max - number
            : min + number;
    }

    private IEnumerable<Constant<BigInteger>> FindConstants(CodeConstants constants)
    {
        return
            from constant in constants.Integers
            from near in new[] { constant.Key - BigInteger.One, constant.Key, constant.Key + BigInteger.One }
            where near >= min && near <= max
            let number = HasZeroInside ? NumberOf(near) : max.Sign < 0 ? max - near : near - min
            select new Constant<BigInteger>(number, (ulong)(near & ulong.MaxValue), constant.Value);
    }

    private BigInteger? ChooseNumber(IRandom? random)
    {
        if (random is null || range <= ulong.MaxValue)
        {
            return EdgeCases.Number(random, (UInt128)BigInteger.Min(range, ulong.MaxValue), [.. edges.Select(static e => (UInt128)BigInteger.Min(e, ulong.MaxValue))]);
        }

        switch (random.Below(16))
        {
            case < 4:
                return edges[random.Below(edges.Length)];
            case < 8:
                var bits = 1 + random.Below((int)range.GetBitLength());
                BigInteger number = new(random.NextUInt64());
                for (var length = 64; length < bits; length += 64)
                {
                    number = (number << 64) | random.NextUInt64();
                }

                number >>= Math.Max(0, (int)number.GetBitLength() - bits);
                return number <= range ? number : null;
            default:
                return null;
        }
    }

    private BigInteger DrawNumber(ConjectureData data, BigInteger? chosen)
    {
        var chosenParts = chosen is { } c ? Split(c, rangeParts.Length) : null;
        var result = BigInteger.Zero;
        var atMax = true;
        for (var i = 0; i < rangeParts.Length; i++)
        {
            // A part only has a limit while all parts before it are at theirs.
            var partMax = atMax ? rangeParts[i] : ulong.MaxValue;
            var part = data.NextInteger(0UL, partMax, chosenParts?[i] <= partMax ? chosenParts[i] : null);
            atMax &= part == partMax;
            result = (result << 64) | part;
        }

        return result;
    }

    /// <summary>Numbers the values 0, -1, 1, -2, 2, ... and goes on with the longer side when the shorter one ends.</summary>
    private BigInteger AroundZero(BigInteger number)
    {
        var shorter = BigInteger.Min(-min, max);
        if (number > shorter * 2)
        {
            var distance = number - shorter;
            return -min > max ? -distance : distance;
        }

        return number.IsEven ? number / 2 : -((number + 1) / 2);
    }

    private BigInteger NumberOf(BigInteger value)
    {
        var shorter = BigInteger.Min(-min, max);
        var distance = BigInteger.Abs(value);
        return distance > shorter ? distance + shorter
            : value.Sign < 0 ? (distance * 2) - 1
            : distance * 2;
    }

    private static ulong[] Split(BigInteger value, int count)
    {
        var parts = new ulong[Math.Max(1, count)];
        for (var i = parts.Length - 1; i >= 0; i--)
        {
            parts[i] = (ulong)(value & ulong.MaxValue);
            value >>= 64;
        }

        return parts;
    }
}