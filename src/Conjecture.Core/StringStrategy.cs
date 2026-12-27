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
    private readonly ulong minLength;
    private readonly ulong maxLength;

    private const int FirstAscii = ' ';
    private const int LastAscii = '~';

    // Letters that take more bytes, sort elsewhere, or change their length or shape with the case. The common ones come
    // first, because shrinking prefers those.
    private const string OtherLetters = "éåæøüßñçłÉÅÆØİıσςΣжЖאعअ中あ한";
    private const string WideCharacters = "😀👍🎉🚀𠮷";

    // The most common ones first. The others of ASCII do the same in most code.
    private const string ControlCharacters = "\n\t\r\0\u001B\b\f\v\a\u0001\u001A\u001F\u007F\u0085";

    // The characters to choose from. Those up to `lastNarrow` take one char, the others two.
    private readonly ulong first;
    private readonly ulong last;
    private readonly ulong? lastNarrow;
    private readonly Func<ulong, int> toCharacter;
    private readonly Func<char, ulong?> toNumber;
    private readonly ulong[] special;
    private readonly ulong[] whiteSpace;

    // The last of the ASCII characters, when others follow that half of the strings do without.
    private readonly ulong? lastPlain;

    /// <summary>Uses printable ASCII, and in half of the strings also some other letters and emoji, and control characters if wanted.</summary>
    internal StringStrategy(int minLength = 0, int maxLength = 20, bool withControl = false)
        : this(minLength, maxLength, withControl ? OtherLetters + ControlCharacters : OtherLetters)
    {
        lastPlain = LastAscii;
    }

    private StringStrategy(int minLength, int maxLength, string others)
        : this(minLength, maxLength, others, [.. (others + WideCharacters).EnumerateRunes().Select(static rune => rune.Value)])
    {
    }

    private StringStrategy(int minLength, int maxLength, string narrowOthers, int[] others)
        : this(
            minLength,
            maxLength,
            FirstAscii,
            LastAscii + (ulong)others.Length,
            LastAscii + (ulong)narrowOthers.Length,
            number => number <= LastAscii ? (int)number : others[(int)number - LastAscii - 1],
            character => character is >= (char)FirstAscii and <= (char)LastAscii ? character
                : narrowOthers.IndexOf(character) is var index and >= 0 ? (ulong)(LastAscii + 1 + index)
                : null,
            CharacterEdgeCases.Between(FirstAscii, LastAscii),

            // By number, not by character.
            [FirstAscii, .. Enumerable.Range(0, others.Length).Where(i => CharacterEdgeCases.IsWhiteSpace(others[i])).Select(static i => LastAscii + 1 + i)])
    {
    }

    internal StringStrategy(int minLength, int maxLength, int minCodePoint, int maxCodePoint)
        : this(
            minLength,
            maxLength,
            Codepoints.ToNumber(minCodePoint),
            Codepoints.ToNumber(maxCodePoint + 1) - 1,
            minCodePoint <= char.MaxValue ? Codepoints.ToNumber(Math.Min(maxCodePoint, char.MaxValue) + 1) - 1 : null,
            Codepoints.FromNumber,
            static character => char.IsSurrogate(character) ? null : Codepoints.ToNumber(character),
            CharacterEdgeCases.Between(minCodePoint, maxCodePoint),
            CharacterEdgeCases.WhiteSpaceBetween(minCodePoint, maxCodePoint))
    {
        if (first > last)
        {
            throw new ArgumentException("The range has only surrogates, which are not characters.", nameof(minCodePoint));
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
            index => alphabet.Characters[(int)index],
            static _ => null,
            [],
            [.. Enumerable.Range(0, alphabet.Characters.Length).Where(i => CharacterEdgeCases.IsWhiteSpace(alphabet.Characters[i]))])
    {
    }

    private StringStrategy(int minLength, int maxLength, ulong first, ulong last, ulong? lastNarrow, Func<ulong, int> toCharacter, Func<char, ulong?> toNumber, int[] special, int[] whiteSpace)
    {
        this.minLength = (ulong)minLength;
        this.maxLength = (ulong)maxLength;
        this.first = first;
        this.last = last;
        this.lastNarrow = lastNarrow;
        this.toCharacter = toCharacter;
        this.toNumber = toNumber;
        this.special = [.. special.Select(Codepoints.ToNumber)];
        this.whiteSpace = [.. whiteSpace.Select(Codepoints.ToNumber)];

        if (lastNarrow is null && minLength == maxLength && minLength % 2 == 1)
        {
            throw new ArgumentException("Every character takes two chars, so the length can't be odd.", nameof(minLength));
        }
    }

    private enum Content
    {
        Mixed,
        Plain,

        /// <summary>Every other character takes two chars, because code that cuts a text in the wrong place needs one right there.</summary>
        Wide,
        WhiteSpace,
        OneCharacter,
    }

    internal override string Generate(ConjectureData data)
    {
        var isWide = lastNarrow is null;
        var maxLast = lastNarrow ?? last;
        var size = isWide ? 2UL : 1UL;
        var minCount = (minLength + size - 1) / size;
        var maxCount = maxLength / size;
        var chosenCount = EdgeCases.Size(data.EdgeCaseRandom, maxCount - minCount) + minCount;
        var constant = !isWide && data.TryChooseConstant(this, static (strategy, constants) => strategy.FindConstants(constants), out var found) ? found : null;
        var chars = new char[(int)(data.NextStringLength(minCount, maxCount, (ulong?)constant?.Length ?? chosenCount) * size)];

        var content = ChooseContent(data.EdgeCaseRandom);
        ulong? previous = null;
        var starts = data.StartCollection(chars.Length / (int)size);
        for (var i = 0; i < chars.Length;)
        {
            var limit = i + 1 < chars.Length ? last : maxLast;
            var chosen = constant is not null && i < constant.Length
                ? toNumber(constant[i])
                : ChooseCharacter(data.EdgeCaseRandom, content, previous);
            var number = data.NextStringChar(first, limit, chosen >= first && chosen <= limit ? chosen : null);
            for (var end = i + Write(number, chars.AsSpan(i)); i < end; i++)
            {
                if (i % (int)size == 0)
                {
                    data.EndElement(starts, i / (int)size);
                }
            }

            previous = number;
        }

        data.EndCollection(starts, chars.Length / (int)size);
        return new(chars);
    }

    private IEnumerable<Constant<string>> FindConstants(CodeConstants constants)
    {
        return constants.Strings
            .Where(c => (ulong)c.Key.Length >= minLength && (ulong)c.Key.Length <= maxLength && c.Key.All(IsAllowed))
            .Select(c => new Constant<string>(c.Key, CodeConstants.IdOf(c.Key), c.Value));

        bool IsAllowed(char character)
        {
            return toNumber(character) is { } number && number >= first && number <= lastNarrow;
        }
    }

    private Content ChooseContent(IRandom? random)
    {
        return random?.Below(32) switch
        {
            0 when whiteSpace.Length > 0 => Content.WhiteSpace,
            1 or 2 => Content.OneCharacter,
            < 10 when lastPlain is not null => Content.Wide,
            < 14 when lastPlain is not null => Content.Plain,
            _ => Content.Mixed,
        };
    }

    private ulong? ChooseCharacter(IRandom? random, Content content, ulong? previous)
    {
        return random is null ? null
            : content == Content.WhiteSpace ? whiteSpace[random.Below(whiteSpace.Length)]
            : previous is not null && (content == Content.OneCharacter || random.Below(16) == 0) ? previous
            : content == Content.Wide && random.Below(2) == 0 ? lastNarrow + 1 + (ulong)random.Below((int)(last - lastNarrow!.Value))
            : CharacterEdgeCases.Choose(random, first, last, special)
                ?? (content == Content.Plain ? first + PrngAdapter.NextUInt64(random, lastPlain!.Value - first) : null);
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