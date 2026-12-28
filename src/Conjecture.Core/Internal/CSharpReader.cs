// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Text;

namespace Conjecture.Internal;

/// <summary>Splits C# code into pieces, and finds the names of parameters in it. Line breaks and comments become a space.</summary>
internal sealed class CSharpReader(string code, string[] parameters)
{
    private readonly List<CallTextPart> parts = [];
    private int position;

    private char Current => Peek(0);

    internal IReadOnlyList<CallTextPart> Read()
    {
        ReadUntil(null);
        return parts;
    }

    private char Peek(int offset)
    {
        return position + offset < code.Length ? code[position + offset] : '\0';
    }

    /// <summary>Reads up to <paramref name="end"/>, which isn't inside other brackets, or to the end of the code.</summary>
    private void ReadUntil(char? end)
    {
        var depth = 0;
        while (position < code.Length && (depth > 0 || Current != end))
        {
            depth += Current switch { '(' or '[' or '{' => 1, ')' or ']' or '}' => -1, _ => 0 };
            ReadPart();
        }
    }

    private void ReadPart()
    {
        if (char.IsWhiteSpace(Current) || (Current == '/' && Peek(1) is '/' or '*'))
        {
            ReadSpace();
        }
        else if (Current == '\'')
        {
            ReadQuoted('\'', isVerbatim: false, isInterpolated: false);
        }
        else if (Current is '"' or '$' || (Current == '@' && Peek(1) is '"' or '$'))
        {
            ReadText();
        }
        else if (char.IsLetter(Current) || Current is '_' or '@')
        {
            ReadName();
        }
        else if (char.IsDigit(Current))
        {
            ReadNumber();
        }
        else
        {
            // Both characters together, so that neither looks like something else.
            Take((Current, Peek(1)) is ('=', '>') or ('.', '.') or ('=', '=') ? 2 : 1);
        }
    }

    private void Take(int length)
    {
        length = Math.Min(length, code.Length - position);
        parts.Add(new(code.Substring(position, length)));
        position += length;
    }

    private void ReadSpace()
    {
        var hasLineBreak = false;
        while (position < code.Length)
        {
            if (Current == '/' && Peek(1) == '/')
            {
                position = IndexAfter("\n");
                hasLineBreak = true;
            }
            else if (Current == '/' && Peek(1) == '*')
            {
                position = IndexAfter("*/");
            }
            else if (char.IsWhiteSpace(Current))
            {
                hasLineBreak |= Current == '\n';
                position++;
            }
            else
            {
                break;
            }
        }

        // A chain is often written with a line for each call.
        var isInsideCall = Current is '.' or ')' || parts is [.., { Text: "(" }];
        if (!hasLineBreak || !isInsideCall)
        {
            parts.Add(new(" "));
        }
    }

    private int IndexAfter(string text)
    {
        var index = code.IndexOf(text, position, StringComparison.Ordinal);
        return index < 0 ? code.Length : index + text.Length;
    }

    private void ReadName()
    {
        var start = position;
        position++;
        while (char.IsLetterOrDigit(Current) || Current == '_')
        {
            position++;
        }

        var text = code[start..position];
        if (text == "static")
        {
            // Lambdas are shorter without it.
            position += char.IsWhiteSpace(Current) ? 1 : 0;
            return;
        }

        parts.Add(new(text, IsMember() ? -1 : Array.IndexOf(parameters, text.TrimStart('@'))));
    }

    /// <summary>Whether the name before the position belongs to something else: <c>x.Name</c>, <c>Name = 1</c> or <c>name: 1</c>.</summary>
    private bool IsMember()
    {
        var before = parts.FindLast(static part => part.Text != " ").Text;
        var next = position;
        while (next < code.Length && char.IsWhiteSpace(code[next]))
        {
            next++;
        }

        var after = next < code.Length ? code[next] : '\0';
        var second = next + 1 < code.Length ? code[next + 1] : '\0';
        return before == "." || (after == '=' && second is not ('=' or '>')) || (after == ':' && before is "(" or ",");
    }

    private void ReadNumber()
    {
        var length = 1;
        while (char.IsLetterOrDigit(Peek(length)) || Peek(length) == '_' || (Peek(length) == '.' && char.IsDigit(Peek(length + 1))))
        {
            length++;
        }

        Take(length);
    }

    private void ReadText()
    {
        var length = 0;
        while (Peek(length) is '$' or '@')
        {
            length++;
        }

        var prefix = code.Substring(position, length);
        var quotes = 0;
        while (Peek(length + quotes) == '"')
        {
            quotes++;
        }

        if (quotes == 0)
        {
            Take(Math.Max(1, length));
        }
        else if (quotes >= 3 && !prefix.Contains('@'))
        {
            // The values in a raw text aren't replaced. The writer notices that and shows them behind the call.
            var start = position;
            position += length + quotes;
            position = IndexAfter(new('"', quotes));
            parts.Add(new(code[start..position]));
        }
        else
        {
            if (length > 0)
            {
                Take(length);
            }

            ReadQuoted('"', prefix.Contains('@'), prefix.Contains('$'));
        }
    }

    private void ReadQuoted(char quote, bool isVerbatim, bool isInterpolated)
    {
        StringBuilder text = new();
        text.Append(quote);
        position++;
        while (position < code.Length && (Current != quote || (isVerbatim && Peek(1) == quote)))
        {
            if (isInterpolated && Current == '{' && Peek(1) != '{')
            {
                parts.Add(new(text.Append('{').ToString()));
                text.Clear();
                position++;
                ReadUntil('}');
                continue;
            }

            var length = (Current == '\\' && !isVerbatim) || Current == quote || (isInterpolated && Current == '{') ? 2 : 1;
            length = Math.Min(length, code.Length - position);
            text.Append(code, position, length);
            position += length;
        }

        position++;
        parts.Add(new(text.Append(quote).ToString()));
    }
}