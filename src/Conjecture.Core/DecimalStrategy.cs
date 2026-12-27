// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using Conjecture.Internal;

namespace Conjecture;

internal sealed class DecimalStrategy : Strategy<decimal>
{
    private const int MaxScale = 28;

    private ConstantPool<decimal>? constants;

    private static readonly decimal[] Special =
    [
        0m, 1m, -1m, 0.1m, 0.01m, 0.5m, 1.5m, 2.5m, decimal.MaxValue, decimal.MinValue, new(1, 0, 0, false, MaxScale), 1.00m,
    ];

    internal override decimal Generate(ConjectureData data)
    {
        var chosen = (ChooseConstant(data) ?? Choose(data.EdgeCaseRandom)) is { } value ? decimal.GetBits(value) : null;

        // The first values shrink the most, so the digits that count the least come last.
        var isNegative = data.NextInteger(0UL, 1UL, chosen is null ? null : (ulong)(chosen[3] < 0 ? 1 : 0)) == 1UL;
        var scale = (byte)data.NextInteger(0UL, MaxScale, chosen is null ? null : (ulong)((chosen[3] >> 16) & 0xFF));
        var hi = DrawPart(data, chosen?[2]);
        var mid = DrawPart(data, chosen?[1]);
        var lo = DrawPart(data, chosen?[0]);
        return new(lo, mid, hi, isNegative, scale);
    }

    private decimal? ChooseConstant(ConjectureData data)
    {
        if (data.Constants is not { } all || data.EdgeCaseRandom is not { } random)
        {
            return null;
        }

        if (constants?.Source != all)
        {
            constants = new(all, all.Decimals.Select(c => (c.Key, c.Value)).Concat(all.Integers.Select(c => ((decimal)c.Key, c.Value))));
        }

        return constants.TryChoose(random, out var constant) ? constant : null;
    }

    private static int DrawPart(ConjectureData data, int? chosen)
    {
        return unchecked((int)data.NextInteger(0UL, uint.MaxValue, chosen is { } part ? (uint)part : null));
    }

    private static decimal? Choose(IRandom? random)
    {
        return random?.Below(16) switch
        {
            < 4 => Special[random.Below(Special.Length)],
            < 7 => new((int)(uint)EdgeCases.SmallNumber(random, uint.MaxValue), 0, 0, random.Below(2) == 0, (byte)random.Below(5)),
            _ => null,
        };
    }
}