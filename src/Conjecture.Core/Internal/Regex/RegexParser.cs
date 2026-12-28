// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;

namespace Conjecture.Internal;

internal static class RegexParser
{
    internal static RegexNode Parse(string pattern, RegexOptions options, UnicodeCoverage coverage = UnicodeCoverage.Ascii)
    {
        Parser parser = new(pattern, options, coverage);
        return parser.ParseAlternation();
    }

    private sealed class Parser(string pattern, RegexOptions options, UnicodeCoverage coverage)
    {
        private const RegexOptions OptionsForCharacters = RegexOptions.IgnoreCase | RegexOptions.Singleline;

        private readonly string pat = pattern;
        private readonly EscapeRanges escapes = new(options, coverage);

        private readonly RegexOptions initial = options;
        private Regex? groups;

        // Options such as (?i) hold until the end of the group they are in.
        private RegexOptions current = options;
        private int pos = 0;
        private int captureCounter = 0;

        private bool AtEnd => pos >= pat.Length;

        private char Current => pat[pos];

        private char Consume()
        {
            var ch = pat[pos];
            pos++;
            return ch;
        }

        internal RegexNode ParseAlternation()
        {
            List<RegexNode> arms = [];
            arms.Add(ParseSequence());

            while (!AtEnd && Current == '|')
            {
                pos++;
                arms.Add(ParseSequence());
            }

            return arms.Count == 1 ? arms[0] : new Alternation(arms);
        }

        private RegexNode ParseSequence()
        {
            List<RegexNode> items = [];

            SkipBlanks();
            while (!AtEnd && Current != '|' && Current != ')')
            {
                if (!TryParseInlineOptions())
                {
                    items.Add(ParseAtomWithQuantifier());
                }

                SkipBlanks();
            }

            return items.Count == 1 ? items[0] : new Sequence(items);
        }

        private RegexNode ParseAtomWithQuantifier()
        {
            var atom = ParseAtom();
            SkipBlanks();
            return TryParseQuantifier(atom);
        }

        /// <summary>Skips comments and, with <see cref="RegexOptions.IgnorePatternWhitespace"/>, white space.</summary>
        private void SkipBlanks()
        {
            var ignoresSpace = current.HasFlag(RegexOptions.IgnorePatternWhitespace);
            while (!AtEnd)
            {
                if (ignoresSpace && Current is ' ' or (>= '\t' and <= '\r'))
                {
                    pos++;
                }
                else if (ignoresSpace && Current == '#')
                {
                    SkipTo('\n');
                }
                else if (pat.AsSpan(pos).StartsWith("(?#"))
                {
                    SkipTo(')');
                    pos++;
                }
                else
                {
                    return;
                }
            }
        }

        private void SkipTo(char end)
        {
            var found = pat.IndexOf(end, pos);
            pos = found < 0 ? pat.Length : found;
        }

        /// <summary>Reads options without a group of their own, such as <c>(?i)</c>.</summary>
        private bool TryParseInlineOptions()
        {
            if (!pat.AsSpan(pos).StartsWith("(?"))
            {
                return false;
            }

            var end = pos + 2;
            var changed = ReadOptions(ref end);
            if (end == pos + 2 || end >= pat.Length || pat[end] != ')')
            {
                return false;
            }

            current = changed;
            pos = end + 1;
            return true;
        }

        private RegexOptions ReadOptions(ref int position)
        {
            var result = current;
            var isOff = false;
            for (; position < pat.Length; position++)
            {
                if (pat[position] is '-' or '+')
                {
                    isOff = pat[position] == '-';
                    continue;
                }

                var option = char.ToLowerInvariant(pat[position]) switch
                {
                    'i' => RegexOptions.IgnoreCase,
                    'm' => RegexOptions.Multiline,
                    'n' => RegexOptions.ExplicitCapture,
                    's' => RegexOptions.Singleline,
                    'x' => RegexOptions.IgnorePatternWhitespace,
                    _ => RegexOptions.None,
                };
                if (option == RegexOptions.None)
                {
                    break;
                }

                result = isOff ? result & ~option : result | option;
            }

            return result;
        }

        /// <summary>Notes the options of <paramref name="node"/>, where they aren't those of the whole pattern.</summary>
        private RegexNode WithCurrentOptions(RegexNode node)
        {
            return ((current ^ initial) & OptionsForCharacters) == 0 ? node : new WithOptions(node, current);
        }

        private RegexNode TryParseQuantifier(RegexNode inner)
        {
            if (AtEnd)
            {
                return inner;
            }

            int min;
            int? max;

            switch (Current)
            {
                case '*':
                    pos++;
                    min = 0;
                    max = null;
                    break;
                case '+':
                    pos++;
                    min = 1;
                    max = null;
                    break;
                case '?':
                    pos++;
                    min = 0;
                    max = 1;
                    break;
                case '{' when IsBraceQuantifier():
                    (min, max) = ParseBraceQuantifier();
                    break;
                default:
                    return inner;
            }

            SkipBlanks();
            var lazy = !AtEnd && Current == '?';
            if (lazy)
            {
                pos++;
            }

            return new Quantifier(inner, min, max, lazy);
        }

        /// <summary>Whether this is {2}, {2,} or {2,3}. Otherwise .NET takes the brace as it is.</summary>
        private bool IsBraceQuantifier()
        {
            var i = SkipDigits(pos + 1);
            if (i == pos + 1)
            {
                return false;
            }

            if (i < pat.Length && pat[i] == ',')
            {
                i = SkipDigits(i + 1);
            }

            return i < pat.Length && pat[i] == '}';
        }

        private int SkipDigits(int from)
        {
            while (from < pat.Length && char.IsAsciiDigit(pat[from]))
            {
                from++;
            }

            return from;
        }

        private (int min, int? max) ParseBraceQuantifier()
        {
            pos++;
            var min = ParseInt();

            if (!AtEnd && Current == '}')
            {
                pos++;
                return (min, min);
            }

            pos++;

            if (!AtEnd && Current == '}')
            {
                pos++;
                return (min, null);
            }

            var max = ParseInt();
            pos++;
            return (min, max);
        }

        private int ParseInt()
        {
            var start = pos;
            pos = SkipDigits(pos);
            return int.Parse(pat.AsSpan(start, pos - start));
        }

        private RegexNode ParseAtom()
        {
            if (AtEnd)
            {
                throw new InvalidOperationException("Unexpected end of pattern");
            }

            var ch = Current;

            if (ch == '(')
            {
                return ParseGroup();
            }

            if (ch == '[')
            {
                return ParseCharClass();
            }

            if (ch == '\\')
            {
                return ParseEscape();
            }

            if (ch == '^')
            {
                pos++;
                return new Anchor(AnchorKind.Start);
            }

            if (ch == '$')
            {
                pos++;
                return new Anchor(AnchorKind.End);
            }

            if (ch == '.')
            {
                pos++;
                return WithCurrentOptions(new Dot());
            }

            pos++;
            return WithCurrentOptions(new Literal(ch));
        }

        private RegexNode ParseGroup()
        {
            var outer = current;
            pos++;
            var group = !AtEnd && Current == '?' ? ParseSpecialGroup() : ParseUnnamedGroup();
            pos++;
            current = outer;
            return group;
        }

        private RegexNode ParseUnnamedGroup()
        {
            if (current.HasFlag(RegexOptions.ExplicitCapture))
            {
                return ParseAlternation();
            }

            captureCounter++;
            var index = captureCounter;
            return new Group(ParseAlternation(), index, null);
        }

        private RegexNode ParseSpecialGroup()
        {
            pos++;
            if (AtEnd)
            {
                throw new InvalidOperationException("Unexpected end of group");
            }

            switch (Current)
            {
                case '=' or '!':
                    return new LookaroundAssertion(IsAhead: true, IsPositive: Consume() == '=', Inner: ParseAlternation());

                case '<' when pos + 1 < pat.Length && pat[pos + 1] is '=' or '!':
                    pos++;
                    return new LookaroundAssertion(IsAhead: false, IsPositive: Consume() == '=', Inner: ParseAlternation());

                case '<' or '\'':
                    return ParseNamedGroup();

                case '(':
                    return ParseConditional();

                case '>' or ':':
                    pos++;
                    return ParseAlternation();

                default:
                    current = ReadOptions(ref pos);
                    pos++;
                    return ParseAlternation();
            }
        }

        private RegexNode ParseNamedGroup()
        {
            var name = ParseGroupName(Consume() == '<' ? '>' : '\'');

            // (?<open-close>...) also takes away a capture, which only .NET can check.
            var dash = name.IndexOf('-');
            name = dash < 0 ? name : name[..dash];
            return name.Length == 0
                ? ParseAlternation()
                : new Group(ParseAlternation(), IndexOf(name), name);
        }

        /// <summary>Reads (?(1)yes|no), (?(name)yes|no) or (?(test)yes|no).</summary>
        private RegexNode ParseConditional()
        {
            int? index = null;
            var end = pat.IndexOf(')', pos);
            if (end > 0 && IndexOf(pat[(pos + 1)..end]) is >= 0 and var found)
            {
                index = found;
                pos = end + 1;
            }
            else
            {
                SkipTest();
            }

            var yes = ParseSequence();
            if (AtEnd || Current != '|')
            {
                return new Conditional(index, yes, new Sequence([]));
            }

            pos++;
            return new Conditional(index, yes, ParseSequence());
        }

        /// <summary>Skips the test of a conditional, which only .NET can check.</summary>
        private void SkipTest()
        {
            if (pos + 1 < pat.Length && pat[pos + 1] == '?')
            {
                ParseGroup();
                return;
            }

            // This looks like a group with a number, but it has none.
            var outer = current;
            pos++;
            ParseAlternation();
            pos++;
            current = outer;
        }

        /// <summary>The number of a group, or -1 if there is none with this name or number.</summary>
        private int IndexOf(string nameOrNumber)
        {
            // .NET knows best, because the groups with a name get their numbers after the others.
            groups ??= new(pat, initial & ~RegexOptions.Compiled);
            return !int.TryParse(nameOrNumber, NumberStyles.None, CultureInfo.InvariantCulture, out var number)
                ? groups.GroupNumberFromName(nameOrNumber)
                : Array.IndexOf(groups.GetGroupNumbers(), number) >= 0 ? number : -1;
        }

        private string ParseGroupName(char terminator)
        {
            var start = pos;
            while (!AtEnd && Current != terminator)
            {
                pos++;
            }

            var name = pat[start..pos];
            pos++;
            return name;
        }

        private RegexNode ParseCharClass()
        {
            (var sampled, var all, var negated) = ReadCharClass();
            return WithCurrentOptions(new CharClass(negated ? all : sampled, negated));
        }

        /// <summary>
        /// Reads a class such as <c>[a-z]</c>, in the same steps as .NET. <c>Sampled</c> has the characters to choose from, and
        /// <c>All</c> every character that the class names.
        /// </summary>
        private (IReadOnlyList<CharRange> Sampled, IReadOnlyList<CharRange> All, bool Negated) ReadCharClass()
        {
            pos++;

            var negated = !AtEnd && Current == '^';
            if (negated)
            {
                pos++;
            }

            List<CharRange> sampled = [];
            List<CharRange> all = [];
            char? rangeStart = null;

            // A bracket at the start is a character, as in []a].
            for (var isFirst = true; !AtEnd && (isFirst || Current != ']'); isFirst = false)
            {
                var ch = Consume();
                var isEscaped = ch == '\\' && !AtEnd;
                if (isEscaped)
                {
                    ch = Consume();
                    if (EscapeRanges.IsShorthand(ch) || ch is 'p' or 'P')
                    {
                        var category = ch is 'p' or 'P' ? ParseCategory() : null;
                        sampled.AddRange(escapes.Sampled(ch, category));
                        all.AddRange(escapes.All(ch, category));
                        continue;
                    }

                    ch = ch == 'b' ? '\b' : UnescapeChar(ch);
                }

                if (rangeStart is { } start)
                {
                    rangeStart = null;
                    if (ch == '[' && !isEscaped)
                    {
                        // The dash didn't start a range, but takes characters away, as in [a-[b]].
                        Add(new(start, start));
                        pos--;
                        return Without(sampled, all, negated);
                    }

                    Add(new(start, ch));
                }
                else if (pos + 1 < pat.Length && Current == '-' && pat[pos + 1] != ']')
                {
                    rangeStart = ch;
                    pos++;
                }
                else if (ch == '-' && !isEscaped && !isFirst && !AtEnd && Current == '[')
                {
                    return Without(sampled, all, negated);
                }
                else
                {
                    Add(new(ch, ch));
                }
            }

            pos++;
            return (sampled, all, negated);

            void Add(CharRange range)
            {
                sampled.Add(range);
                all.Add(range);
            }
        }

        /// <summary>Takes away the class that comes next, as in <c>[a-z-[aeiou]]</c>.</summary>
        private (IReadOnlyList<CharRange> Sampled, IReadOnlyList<CharRange> All, bool Negated) Without(
            IReadOnlyList<CharRange> sampled, IReadOnlyList<CharRange> all, bool negated)
        {
            (_, var taken, var takesOthers) = ReadCharClass();
            pos++;

            var allowed = takesOthers ? WithBothCases(taken) : Others(WithBothCases(taken));
            var left = CharRangeHelpers.IntersectRangeLists(negated ? Others(WithBothCases(all)) : WithBothCases(all), allowed);
            var simplest = negated ? [] : CharRangeHelpers.IntersectRangeLists(WithBothCases(sampled), allowed);
            return (simplest.Count > 0 ? simplest : RegexCharacters.Simplest(left, coverage), left, false);
        }

        private IReadOnlyList<CharRange> WithBothCases(IReadOnlyList<CharRange> ranges)
        {
            return current.HasFlag(RegexOptions.IgnoreCase) ? RegexCharacters.ExpandCaseInsensitive(ranges) : ranges;
        }

        private static IReadOnlyList<CharRange> Others(IReadOnlyList<CharRange> ranges)
        {
            return CharRangeHelpers.ComplementRanges(ranges, '\0', '\uFFFF');
        }

        private RegexNode ParseEscape()
        {
            pos++;
            if (AtEnd)
            {
                throw new InvalidOperationException("Unexpected end after backslash");
            }

            var ch = Consume();

            if (ch == 'b')
            {
                return new Anchor(AnchorKind.WordBoundary);
            }

            if (ch is 'A' or 'G')
            {
                return new Anchor(AnchorKind.Start);
            }

            if (ch is 'z' or 'Z')
            {
                return new Anchor(AnchorKind.End);
            }

            if (ch == 'B')
            {
                return new Anchor(AnchorKind.NonWordBoundary);
            }

            if (EscapeRanges.IsShorthand(ch))
            {
                return new CharClass(escapes.Sampled(ch), false);
            }

            if (ch == 'p' || ch == 'P')
            {
                return new UnicodeCategory(ParseCategory(), ch == 'P');
            }

            if (ch == 'k')
            {
                var name = ParseGroupName(Consume() == '<' ? '>' : '\'');
                return char.IsAsciiDigit(name[0]) ? new Backreference(IndexOf(name)) : new NamedBackreference(name);
            }

            if (ch is >= '1' and <= '9')
            {
                // Without a group of this number, it is a character in octal digits.
                var end = SkipDigits(pos);
                if (IndexOf(pat[(pos - 1)..end]) is >= 0 and var index)
                {
                    pos = end;
                    return new Backreference(index);
                }
            }

            return WithCurrentOptions(new Literal(UnescapeChar(ch)));
        }

        private string ParseCategory()
        {
            pos++;
            return ParseGroupName('}');
        }

        private char UnescapeChar(char ch)
        {
            return ch switch
            {
                'n' => '\n',
                'r' => '\r',
                't' => '\t',
                'f' => '\f',
                'a' => '\a',
                'e' => '\e',
                'v' => '\v',
                'x' => ParseHex(2),
                'u' => ParseHex(4),
                'c' => (char)(Consume() & 0x1F),
                >= '0' and <= '7' => ParseOctal(ch - '0'),
                _ => ch,
            };
        }

        private char ParseHex(int length)
        {
            pos += length;
            return (char)Convert.ToInt32(pat[(pos - length)..pos], 16);
        }

        private char ParseOctal(int value)
        {
            for (var i = 0; i < 2 && !AtEnd && Current is >= '0' and <= '7'; i++)
            {
                value = (value * 8) + Consume() - '0';
            }

            return (char)(value & 0xFF);
        }
    }
}