// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Buffers;
using System.Globalization;
using System.Text;

namespace Conjecture.Internal;

/// <summary>Writes text the way it looks in C# code, so that characters that can't be seen are escaped.</summary>
internal static class TextEscaper
{
    // Shorter runs are easier to read as they are.
    private const int MinRunLength = 50;

    /// <summary>Writes text as a C# expression. The same character many times becomes <c>new string('a', 1000)</c>.</summary>
    internal static string Quote(string text)
    {
        List<string> parts = [];
        var start = 0;
        for (var i = 0; i < text.Length;)
        {
            var end = i + 1;
            while (end < text.Length && text[end] == text[i])
            {
                end++;
            }

            if (end - i >= MinRunLength)
            {
                if (i > start)
                {
                    parts.Add($"\"{Escape(text[start..i], '"')}\"");
                }

                parts.Add($"new string('{Escape(text[i].ToString(), '\'')}', {end - i})");
                start = end;
            }

            i = end;
        }

        if (start < text.Length || parts.Count == 0)
        {
            parts.Add($"\"{Escape(text[start..], '"')}\"");
        }

        return string.Join(" + ", parts);
    }

    /// <summary>Escapes <paramref name="text"/> for a literal between two of <paramref name="quote"/>.</summary>
    internal static string Escape(string text, char quote)
    {
        StringBuilder result = new(text.Length);

        // A combining mark changes the character before it. Without one it would change the quote or an escape.
        var hasBase = false;
        for (var i = 0; i < text.Length;)
        {
            var isValid = Rune.DecodeFromUtf16(text.AsSpan(i), out var rune, out var length) == OperationStatus.Done;
            var escaped = isValid ? EscapeRune(rune, quote, hasBase) : $"\\u{(int)text[i]:X4}";
            result.Append(escaped ?? rune.ToString());
            hasBase = escaped is null;
            i += length;
        }

        return result.ToString();
    }

    private static string? EscapeRune(Rune rune, char quote, bool hasBase)
    {
        return rune.Value == quote ? $"\\{quote}"
            : rune.Value switch
            {
                '\\' => @"\\",
                '\0' => @"\0",
                '\n' => @"\n",
                '\r' => @"\r",
                '\t' => @"\t",
                ' ' => null,
                _ when IsVisible(rune, hasBase) => null,
                <= char.MaxValue => $"\\u{rune.Value:X4}",
                _ => $"\\U{rune.Value:X8}",
            };
    }

    /// <summary>Whether a person can see a character. A space isn't visible, and a combining mark only is after another character.</summary>
    internal static bool IsVisible(Rune rune, bool hasBase)
    {
        return Rune.GetUnicodeCategory(rune) switch
        {
            System.Globalization.UnicodeCategory.Control
                or System.Globalization.UnicodeCategory.Format
                or System.Globalization.UnicodeCategory.LineSeparator
                or System.Globalization.UnicodeCategory.ParagraphSeparator
                or System.Globalization.UnicodeCategory.SpaceSeparator
                or System.Globalization.UnicodeCategory.PrivateUse
                or System.Globalization.UnicodeCategory.OtherNotAssigned => false,
            System.Globalization.UnicodeCategory.NonSpacingMark
                or System.Globalization.UnicodeCategory.SpacingCombiningMark
                or System.Globalization.UnicodeCategory.EnclosingMark => hasBase,
            _ => true,
        };
    }
}