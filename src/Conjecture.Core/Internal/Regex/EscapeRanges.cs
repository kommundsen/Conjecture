// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Collections.Concurrent;
using System.Text.RegularExpressions;

namespace Conjecture.Internal;

/// <summary>The characters that escapes such as <c>\d</c> and <c>\p{L}</c> stand for.</summary>
internal sealed class EscapeRanges(RegexOptions options, UnicodeCoverage coverage)
{
    private static readonly CharRange[] AfterAscii = [new('\u0080', '\uFFFF')];

    private static readonly CharRange[] Word = [new('a', 'z'), new('A', 'Z'), new('0', '9'), new('_', '_')];
    private static readonly CharRange[] Space = [new(' ', ' '), new('\t', '\t'), new('\n', '\n'), new('\r', '\r'), new('\f', '\f')];

    private static readonly ConcurrentDictionary<(string Escape, bool IsEcmaScript), CharRange[]> Known = new();

    private readonly bool isEcmaScript = options.HasFlag(RegexOptions.ECMAScript);

    internal static bool IsShorthand(char escape)
    {
        return escape is 'd' or 'D' or 'w' or 'W' or 's' or 'S';
    }

    /// <summary>All characters that the escape matches, in order.</summary>
    internal CharRange[] All(char escape, string? category = null)
    {
        var text = category is null ? $"\\{escape}" : $"\\{escape}{{{category}}}";
        return Known.GetOrAdd((text, isEcmaScript), static key => Find(key.Escape, key.IsEcmaScript));
    }

    /// <summary>The characters to choose from, with the simplest first.</summary>
    internal IReadOnlyList<CharRange> Sampled(char escape, string? category = null)
    {
        var all = All(escape, category);
        var simplest = escape switch
        {
            'w' => Word,

            // More than the space, although the others can't be seen.
            's' => Space,
            _ => RegexCharacters.Simplest(all, UnicodeCoverage.Ascii),
        };
        return coverage == UnicodeCoverage.Ascii ? simplest
            : escape is 'w' or 's' ? [.. simplest, .. CharRangeHelpers.IntersectRangeLists(AfterAscii, all)]
            : RegexCharacters.Simplest(all, coverage);
    }

    /// <summary>Asks .NET, because its idea of a word character is its own.</summary>
    private static CharRange[] Find(string escape, bool isEcmaScript)
    {
        Regex regex = new(escape, isEcmaScript ? RegexOptions.ECMAScript : RegexOptions.CultureInvariant);
        List<CharRange> ranges = [];
        for (var i = 0; i <= char.MaxValue; i++)
        {
            var character = (char)i;
            if (!regex.IsMatch(new ReadOnlySpan<char>(in character)))
            {
                continue;
            }

            if (ranges.Count > 0 && ranges[^1].High == i - 1)
            {
                ranges[^1] = new(ranges[^1].Low, character);
            }
            else
            {
                ranges.Add(new(character, character));
            }
        }

        return [.. ranges];
    }
}