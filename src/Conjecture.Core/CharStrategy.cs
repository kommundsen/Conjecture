// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using Conjecture.Internal;

namespace Conjecture;

internal sealed class CharStrategy : Strategy<char>
{
    // Unlike a string, a single char can be half of a surrogate pair.
    private static readonly ulong[] Special = [.. CharacterEdgeCases.Between(0, char.MaxValue).Select(static c => (ulong)c), 0xD800, 0xDFFF];

    internal override char Generate(ConjectureData data)
    {
        var chosen = data.TryChooseConstant(this, static (_, constants) => FindConstants(constants), out var constant)
            ? constant
            : CharacterEdgeCases.Choose(data.EdgeCaseRandom, 0, char.MaxValue, Special);
        return (char)data.NextInteger(0UL, char.MaxValue, chosen);
    }

    // A character is a number in compiled code.
    private static IEnumerable<Constant<ulong>> FindConstants(CodeConstants constants)
    {
        return constants.Integers.Where(c => c.Key is >= 0 and <= char.MaxValue).Select(c => new Constant<ulong>((ulong)c.Key, (ulong)c.Key, c.Value));
    }
}