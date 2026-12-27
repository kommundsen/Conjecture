// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace Conjecture.Internal;

internal static class RegexParser
{
    internal static RegexNode Parse(string pattern, RegexOptions options, UnicodeCoverage coverage = UnicodeCoverage.Ascii)
    {
        Parser parser = new(pattern, new(options, coverage));
        return parser.ParseAlternation();
    }

    private sealed class Parser(string pattern, EscapeRanges escapes)
    {
        private readonly string pat = pattern;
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

            while (!AtEnd && Current != '|' && Current != ')')
            {
                var atom = ParseAtomWithQuantifier();
                items.Add(atom);
            }

            return items.Count == 1 ? items[0] : new Sequence(items);
        }

        private RegexNode ParseAtomWithQuantifier()
        {
            var atom = ParseAtom();
            return TryParseQuantifier(atom);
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
                case '{':
                    (min, max) = ParseBraceQuantifier();
                    break;
                default:
                    return inner;
            }

            var lazy = !AtEnd && Current == '?';
            if (lazy)
            {
                pos++;
            }

            return new Quantifier(inner, min, max, lazy);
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
            while (!AtEnd && char.IsDigit(Current))
            {
                pos++;
            }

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
                return new Dot();
            }

            pos++;
            return new Literal(ch);
        }

        private RegexNode ParseGroup()
        {
            pos++;

            if (!AtEnd && Current == '?')
            {
                pos++;

                if (!AtEnd && Current == '<')
                {
                    pos++;
                    if (!AtEnd && (Current == '=' || Current == '!'))
                    {
                        var isPositive = Current == '=';
                        pos++;
                        var inner = ParseAlternation();
                        pos++;
                        return new LookaroundAssertion(inner, false, isPositive);
                    }
                    else
                    {
                        var name = ParseGroupName('>');
                        captureCounter++;
                        var captureIdx = captureCounter;
                        var inner = ParseAlternation();
                        pos++;
                        return new Group(inner, captureIdx, name);
                    }
                }

                if (!AtEnd && Current == '=')
                {
                    pos++;
                    var inner = ParseAlternation();
                    pos++;
                    return new LookaroundAssertion(inner, true, true);
                }

                if (!AtEnd && Current == '!')
                {
                    pos++;
                    var inner = ParseAlternation();
                    pos++;
                    return new LookaroundAssertion(inner, true, false);
                }

                if (!AtEnd && Current == ':')
                {
                    pos++;
                }

                var ncInner = ParseAlternation();
                pos++;
                return ncInner;
            }

            captureCounter++;
            var idx = captureCounter;
            var groupInner = ParseAlternation();
            pos++;
            return new Group(groupInner, idx, null);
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
            pos++;

            var negated = !AtEnd && Current == '^';
            if (negated)
            {
                pos++;
            }

            List<CharRange> ranges = [];

            while (!AtEnd && Current != ']')
            {
                if (Current == '\\')
                {
                    pos++;
                    var escaped = Consume();
                    if (EscapeRanges.IsShorthand(escaped))
                    {
                        ranges.AddRange(negated ? escapes.All(escaped) : escapes.Sampled(escaped));
                    }
                    else if (escaped is 'p' or 'P')
                    {
                        var category = ParseCategory();
                        ranges.AddRange(negated ? escapes.All(escaped, category) : escapes.Sampled(escaped, category));
                    }
                    else
                    {
                        var low = escaped == 'b' ? '\b' : UnescapeChar(escaped);
                        if (!AtEnd && Current == '-' && pos + 1 < pat.Length && pat[pos + 1] != ']')
                        {
                            pos++;
                            ranges.Add(new CharRange(low, ParseRangeEnd()));
                        }
                        else
                        {
                            ranges.Add(new CharRange(low, low));
                        }
                    }
                }
                else
                {
                    var low = Consume();
                    if (!AtEnd && Current == '-' && pos + 1 < pat.Length && pat[pos + 1] != ']')
                    {
                        pos++;
                        ranges.Add(new CharRange(low, ParseRangeEnd()));
                    }
                    else
                    {
                        ranges.Add(new CharRange(low, low));
                    }
                }
            }

            pos++;

            return new CharClass(ranges, negated);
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
                pos++;
                var name = ParseGroupName('>');
                return new NamedBackreference(name);
            }

            if (ch is >= '1' and <= '9')
            {
                var index = ch - '0';
                return new Backreference(index);
            }

            return new Literal(UnescapeChar(ch));
        }

        private string ParseCategory()
        {
            pos++;
            return ParseGroupName('}');
        }

        private char ParseRangeEnd()
        {
            var end = Consume();
            return end != '\\' ? end
                : Consume() is var escaped && escaped == 'b' ? '\b'
                : UnescapeChar(escaped);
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
                '0' => ParseOctal(),
                _ => ch,
            };
        }

        private char ParseHex(int length)
        {
            pos += length;
            return (char)Convert.ToInt32(pat[(pos - length)..pos], 16);
        }

        private char ParseOctal()
        {
            var value = 0;
            for (var i = 0; i < 2 && !AtEnd && Current is >= '0' and <= '7'; i++)
            {
                value = (value * 8) + Consume() - '0';
            }

            return (char)value;
        }
    }
}