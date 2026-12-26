// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Text;

namespace Conjecture.Internal;

/// <summary>Characters that break code more often than others.</summary>
internal static class CharacterEdgeCases
{
    private static readonly int[] Special =
    [
        ' ', '\0', '\t', '\n', '\r', '"', '\'', '\\', '/', '%', '<', '&', ',', '0', 'a', 'A', '~', 0x7F,

        // Next line and the no-break space count as white space, the zero-width space doesn't.
        0x85, 0xA0, 0x200B,

        // Change their length or have no exact match when the case changes: ß, dotted I, dotless i.
        0xDF, 0x130, 0x131,

        // A combining accent, a zero-width joiner, a mark that turns the text around, and a byte order mark.
        0x301, 0x200D, 0x202E, 0xFEFF,

        // The first and last characters around the surrogates, and an emoji.
        0xD7FF, 0xE000, 0xFFFD, 0xFFFF, 0x10000, 0x1F600, 0x10FFFF,
    ];

    private static readonly int[] WhiteSpace = [.. Enumerable.Range(0, 0x3001).Where(IsWhiteSpace)];

    /// <summary>The special characters from <paramref name="min"/> to <paramref name="max"/>.</summary>
    internal static int[] Between(int min, int max)
    {
        return [.. Special.Where(c => c >= min && c <= max)];
    }

    internal static int[] WhiteSpaceBetween(int min, int max)
    {
        return [.. WhiteSpace.Where(c => c >= min && c <= max)];
    }

    internal static bool IsWhiteSpace(int codepoint)
    {
        return Rune.IsValid(codepoint) && Rune.IsWhiteSpace(new(codepoint));
    }

    /// <summary>
    /// Chooses one of <paramref name="special"/>, or a character close to <paramref name="first"/> when there are so many that
    /// common ones are rare.
    /// </summary>
    /// <param name="random">Where to choose with.</param>
    /// <param name="first">The first of the numbered characters.</param>
    /// <param name="last">The last of the numbered characters.</param>
    /// <param name="special">The numbers of the special characters.</param>
    internal static ulong? Choose(IRandom? random, ulong first, ulong last, ulong[] special)
    {
        if (random is null)
        {
            return null;
        }

        var choice = random.Below(16);
        if (choice < 3 && special.Length > 0)
        {
            return special[random.Below(special.Length)];
        }

        return choice < 7 && last - first > 0xFF ? first + PrngAdapter.NextUInt64(random, 0x7F) : null;
    }
}