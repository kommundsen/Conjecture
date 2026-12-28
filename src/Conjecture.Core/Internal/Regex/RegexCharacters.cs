// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Collections.Concurrent;
using System.Text.RegularExpressions;

namespace Conjecture.Internal;

/// <summary>The characters to choose from for a part of a pattern, with the simplest first.</summary>
internal sealed class RegexCharacters(RegexOptions options, UnicodeCoverage coverage)
{
    private const char LastAscii = '\u007F';

    // Printable ASCII. A counterexample is easier to read with letters than with punctuation.
    private static readonly CharRange[] Printable =
    [
        new('a', 'z'), new('A', 'Z'), new('0', '9'), new(' ', '/'), new(':', '@'), new('[', '`'), new('{', '~'),
    ];

    private static readonly CharRange[] Control = [new('\0', '\u001F'), new(LastAscii, LastAscii)];

    // Without the surrogates, because half of a pair is not a character.
    private static readonly CharRange[] AfterAscii = [new('\u0080', '\uD7FF'), new('\uE000', '\uFFFF')];

    private readonly EscapeRanges escapes = new(options, coverage);

    // With all of Unicode there can be hundreds of ranges, too many to work out for every character.
    private readonly ConcurrentDictionary<RegexNode, IReadOnlyList<CharRange>> known = new();

    internal IReadOnlyList<CharRange> For(RegexNode node)
    {
        return known.GetOrAdd(node, Find);
    }

    /// <summary>
    /// The part of <paramref name="matching"/> that <see cref="UnicodeCoverage"/> asks for. With <see cref="UnicodeCoverage.Ascii"/>
    /// that is printable ASCII, or the closest to it that there is.
    /// </summary>
    internal IReadOnlyList<CharRange> Simplest(IReadOnlyList<CharRange> matching)
    {
        return Simplest(matching, coverage);
    }

    internal static IReadOnlyList<CharRange> Simplest(IReadOnlyList<CharRange> matching, UnicodeCoverage coverage)
    {
        List<CharRange> found = [];
        foreach (var part in new[] { Printable, Control, AfterAscii })
        {
            if (found.Count == 0 || coverage == UnicodeCoverage.Full)
            {
                found.AddRange(CharRangeHelpers.IntersectRangeLists(part, matching));
            }
        }

        return found.Count > 0 ? found : matching;
    }

    private IReadOnlyList<CharRange> Find(RegexNode node)
    {
        return node switch
        {
            CharClass { Negated: true } cc => Simplest(CharRangeHelpers.ComplementRanges(WithBothCases(cc.Ranges), '\0', '\uFFFF')),
            CharClass cc => WithBothCases(cc.Ranges),
            Dot => [.. Simplest([new('\0', '\t'), new('\v', '\uFFFF')]), .. options.HasFlag(RegexOptions.Singleline) ? [new('\n', '\n')] : Array.Empty<CharRange>()],
            WithOptions { Inner: Literal literal } with => new RegexCharacters(with.Options, coverage).WithBothCases([new(literal.Ch, literal.Ch)]),
            WithOptions with => new RegexCharacters(with.Options, coverage).Find(with.Inner),
            UnicodeCategory category => escapes.Sampled(category.Negated ? 'P' : 'p', category.Category),
            _ => throw new ArgumentOutOfRangeException(nameof(node), node, "Only a part that stands for one character has characters."),
        };
    }

    private IReadOnlyList<CharRange> WithBothCases(IReadOnlyList<CharRange> ranges)
    {
        return options.HasFlag(RegexOptions.IgnoreCase) ? ExpandCaseInsensitive(ranges) : ranges;
    }

    internal static IReadOnlyList<CharRange> ExpandCaseInsensitive(IReadOnlyList<CharRange> ranges)
    {
        List<CharRange> expanded = [.. ranges];
        foreach (var r in ranges)
        {
            // If this is a uniform-case letter range, emit the paired case as a single range.
            var lo = (char)r.Low;
            var hi = (char)r.High;
            if (lo == hi)
            {
                // Singleton — expand individually.
                if (char.IsLower(lo))
                {
                    expanded.Add(new CharRange(char.ToUpper(lo), char.ToUpper(lo)));
                }
                else if (char.IsUpper(lo))
                {
                    expanded.Add(new CharRange(char.ToLower(lo), char.ToLower(lo)));
                }
            }
            else if (char.IsAsciiLetterLower(lo) && char.IsAsciiLetterLower(hi))
            {
                // Contiguous lowercase range → add the paired uppercase range.
                expanded.Add(new CharRange(char.ToUpper(lo), char.ToUpper(hi)));
            }
            else if (char.IsAsciiLetterUpper(lo) && char.IsAsciiLetterUpper(hi))
            {
                // Contiguous uppercase range → add the paired lowercase range.
                expanded.Add(new CharRange(char.ToLower(lo), char.ToLower(hi)));
            }
            else
            {
                // Mixed / partial / non-letter range — expand char by char but coalesce.
                List<char> extras = [];
                for (int cp = r.Low; cp <= r.High; cp++)
                {
                    var c = (char)cp;
                    if (char.IsLower(c))
                    {
                        extras.Add(char.ToUpper(c));
                    }
                    else if (char.IsUpper(c))
                    {
                        extras.Add(char.ToLower(c));
                    }
                }

                // Coalesce adjacent extras into ranges.
                extras.Sort();
                for (var i = 0; i < extras.Count;)
                {
                    var start = extras[i];
                    var end = start;
                    while (i + 1 < extras.Count && extras[i + 1] == end + 1)
                    {
                        i++;
                        end = extras[i];
                    }

                    expanded.Add(new CharRange(start, end));
                    i++;
                }
            }
        }

        return expanded;
    }
}