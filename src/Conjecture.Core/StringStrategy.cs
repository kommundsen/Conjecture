// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

// Derived from the Python Hypothesis library.
// Original copyright: Copyright (c) 2013-present, David R. MacIver and contributors.

using System.Text;

using Conjecture.Internal;

namespace Conjecture;

/// <summary>
/// Generates strings whose <see cref="string.Length"/> is in the limits. A character above U+FFFF takes two chars,
/// so it is never split and counts twice.
/// </summary>
internal sealed class StringStrategy : Strategy<string>
{
    private const int FirstSurrogate = 0xD800;
    private const int LastSurrogate = 0xDFFF;
    private const int SurrogateCount = LastSurrogate - FirstSurrogate + 1;

    private readonly ulong minLength;
    private readonly ulong maxLength;

    // The characters to choose from. Those up to `lastNarrow` take one char, the others two.
    private readonly ulong first;
    private readonly ulong last;
    private readonly ulong? lastNarrow;
    private readonly Func<ulong, int> toCharacter;

    internal StringStrategy(int minLength = 0, int maxLength = 20, int minCodepoint = 32, int maxCodepoint = 126)
        : this(
            minLength,
            maxLength,
            SkipSurrogates(minCodepoint),
            SkipSurrogates(maxCodepoint + 1) - 1,
            minCodepoint <= char.MaxValue ? SkipSurrogates(Math.Min(maxCodepoint, char.MaxValue) + 1) - 1 : null,
            AddSurrogates)
    {
        if (first > last)
        {
            throw new ArgumentException("The range has only surrogates, which are not characters.", nameof(minCodepoint));
        }
    }

    internal StringStrategy(string alphabet, int minLength = 0, int maxLength = 20)
        : this(minLength, maxLength, SplitAlphabet(alphabet))
    {
    }

    private StringStrategy(int minLength, int maxLength, (int[] Characters, int NarrowCount) alphabet)
        : this(
            minLength,
            maxLength,
            0,
            (ulong)alphabet.Characters.Length - 1,
            alphabet.NarrowCount > 0 ? (ulong)alphabet.NarrowCount - 1 : null,
            index => alphabet.Characters[(int)index])
    {
    }

    private StringStrategy(int minLength, int maxLength, ulong first, ulong last, ulong? lastNarrow, Func<ulong, int> toCharacter)
    {
        this.minLength = (ulong)minLength;
        this.maxLength = (ulong)maxLength;
        this.first = first;
        this.last = last;
        this.lastNarrow = lastNarrow;
        this.toCharacter = toCharacter;

        if (lastNarrow is null && minLength == maxLength && minLength % 2 == 1)
        {
            throw new ArgumentException("Every character takes two chars, so the length can't be odd.", nameof(minLength));
        }
    }

    internal override string Generate(ConjectureData data)
    {
        if (lastNarrow is not { } narrow)
        {
            var pairs = new char[2 * (int)data.NextStringLength((minLength + 1) / 2, maxLength / 2)];
            for (var i = 0; i < pairs.Length;)
            {
                i += Write(data.NextStringChar(first, last), pairs.AsSpan(i));
            }

            return new(pairs);
        }

        var chars = new char[(int)data.NextStringLength(minLength, maxLength)];
        for (var i = 0; i < chars.Length;)
        {
            var hasRoomForTwo = i + 1 < chars.Length;
            i += Write(data.NextStringChar(first, hasRoomForTwo ? last : narrow), chars.AsSpan(i));
        }

        return new(chars);
    }

    private int Write(ulong number, Span<char> destination)
    {
        var character = toCharacter(number);
        if (character > char.MaxValue)
        {
            return new Rune(character).EncodeToUtf16(destination);
        }

        destination[0] = (char)character;
        return 1;
    }

    /// <summary>Numbers the codepoints without the surrogates. Below the surrogates the number is the codepoint.</summary>
    private static ulong SkipSurrogates(int codepoint)
    {
        return codepoint switch
        {
            < FirstSurrogate => (ulong)codepoint,
            <= LastSurrogate => FirstSurrogate,
            _ => (ulong)(codepoint - SurrogateCount),
        };
    }

    private static int AddSurrogates(ulong number)
    {
        var codepoint = (int)number;
        return codepoint < FirstSurrogate ? codepoint : codepoint + SurrogateCount;
    }

    private static (int[] Characters, int NarrowCount) SplitAlphabet(string alphabet)
    {
        if (alphabet.Length == 0)
        {
            throw new ArgumentException("Alphabet must not be empty.", nameof(alphabet));
        }

        List<int> narrow = [];
        List<int> wide = [];
        for (var i = 0; i < alphabet.Length; i++)
        {
            if (char.IsSurrogatePair(alphabet, i))
            {
                wide.Add(char.ConvertToUtf32(alphabet, i));
                i++;
            }
            else
            {
                narrow.Add(alphabet[i]);
            }
        }

        return ([.. narrow, .. wide], narrow.Count);
    }
}