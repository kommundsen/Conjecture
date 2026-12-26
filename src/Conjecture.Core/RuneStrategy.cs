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

        var number = data.NextInteger(0UL, last, CharacterEdgeCases.Choose(data.EdgeCaseRandom, 0, last, special));
        return new(Codepoints.FromNumber(number + Codepoints.ToNumber(min.Value)));
    }
}