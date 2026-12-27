// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Text;

using Conjecture.Internal;

namespace Conjecture;

internal sealed class RuneStrategy(Rune min, Rune max) : Strategy<Rune>
{
    private readonly ulong last = Codepoints.ToNumber(max.Value) - Codepoints.ToNumber(min.Value);
    private readonly ulong[] special =
        [.. CharacterEdgeCases.Between(min.Value, max.Value).Append(min.Value).Append(max.Value).Select(c => Codepoints.ToNumber(c) - Codepoints.ToNumber(min.Value))];

    internal override Rune Generate(ConjectureData data)
    {
        if (min == max)
        {
            return min;
        }

        var chosen = data.TryChooseConstant(this, static (strategy, constants) => strategy.FindConstants(constants), out var constant)
            ? constant
            : CharacterEdgeCases.Choose(data.EdgeCaseRandom, 0, last, special);
        var number = data.NextInteger(0UL, last, chosen);
        return new(Codepoints.FromNumber(number + Codepoints.ToNumber(min.Value)));
    }

    // A character is a number in compiled code.
    private IEnumerable<Constant<ulong>> FindConstants(CodeConstants constants)
    {
        return constants.Integers
            .Where(c => c.Key >= min.Value && c.Key <= max.Value && Rune.IsValid((int)c.Key))
            .Select(c => new Constant<ulong>(Codepoints.ToNumber((int)c.Key) - Codepoints.ToNumber(min.Value), (ulong)c.Key, c.Value));
    }
}