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
    private readonly bool isLimited;

    private const int FirstAscii = ' ';
    private const int LastAscii = '~';

    // Letters that take more bytes, sort elsewhere, or change their length or shape with the case. The common ones come
    // first, because shrinking prefers those.
    private const string OtherLetters = "éåæøüßñçłÉÅÆØİıσςΣжЖאعअ中あ한";
    private const string WideCharacters = "😀👍🎉🚀𠮷";

    // Text from people has these, and code that reads line by line or separates values breaks on them.
    private const string LineBreaksAndTab = "\n\t\r";

    /// <summary>The most common ones first. The others of ASCII do the same in most code.</summary>
    internal const string ControlCharacters = LineBreaksAndTab + "\0\u001B\b\f\v\a\u0001\u001A\u001F\u007F\u0085";

    // The characters to choose from. Those up to `lastNarrow` take one char, the others two.
    private readonly ulong first;
    private readonly ulong last;
    private readonly ulong? lastNarrow;
    private readonly Func<ulong, int> toCharacter;
    private readonly Func<char, ulong?> toNumber;
    private readonly ulong[] special;
    private readonly ulong[] whiteSpace;

    // The constants that are parts of a text have their own pool.
    private readonly Parts parts;

    // The last of the ASCII characters, when others follow that half of the strings do without.
    private readonly ulong? lastPlain;

    /// <summary>Uses printable ASCII, and in half of the strings also some other letters, emoji and control characters. By default those are only line breaks and tabs.</summary>
    internal StringStrategy(int minLength = 0, int maxLength = 20, string controlCharacters = LineBreaksAndTab)
        : this(minLength, maxLength, OtherLetters + controlCharacters, [.. (OtherLetters + controlCharacters + WideCharacters).EnumerateRunes().Select(static rune => rune.Value)])
    {
        lastPlain = LastAscii;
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
        parts = new(this);
        this.minLength = (ulong)minLength;
        this.maxLength = (ulong)CollectionElements.LimitSize(minLength, maxLength);
        isLimited = this.maxLength < (ulong)maxLength;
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

        /// <summary>Characters and texts that the code under test looks for, between others.</summary>
        FromCode,
        Plain,

        /// <summary>Every other character takes two chars, because code that cuts a text in the wrong place needs one right there.</summary>
        Wide,
        WhiteSpace,
        OneCharacter,
    }

    internal override string Generate(ConjectureData data)
    {
        if (isLimited)
        {
            data.NoteLimitedSize((int)maxLength);
        }

        var isWide = lastNarrow is null;
        var maxLast = lastNarrow ?? last;
        var size = isWide ? 2UL : 1UL;
        var minCount = (minLength + size - 1) / size;
        var maxCount = maxLength / size;
        var chosenCount = EdgeCases.Size(data.EdgeCaseRandom, maxCount - minCount) + minCount;
        var start = isWide ? null
            : data.TryChooseConstant(this, static (strategy, constants) => strategy.FindConstants(constants), out var found) ? ToNumbers(found)
            : RepeatEarlier(data);
        var chosenLength = start is null ? chosenCount : (ulong)start.Sum(WidthOf);
        var chars = new char[(int)(data.NextStringLength(minCount, maxCount, chosenLength >= minCount && chosenLength <= maxCount ? chosenLength : null) * size)];

        // What to draw next, when that is decided already.
        Queue<ulong>? next = start is null ? null : new(start);
        var content = ChooseContent(data.EdgeCaseRandom);
        ulong? previous = null;
        var starts = data.StartCollection(chars.Length / (int)size);
        for (var i = 0; i < chars.Length;)
        {
            var limit = i + 1 < chars.Length ? last : maxLast;
            if (content == Content.FromCode && next is not { Count: > 0 } && data.EdgeCaseRandom!.Below(3) == 0
                && data.TryChooseConstantAlways(parts, static (parts, constants) => parts.Strategy.FindParts(constants), out var part))
            {
                next = new(ToNumbers(part));
            }

            var chosen = next is { Count: > 0 } ? next.Dequeue() : ChooseCharacter(data.EdgeCaseRandom, content, previous);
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
        return new(data.SwapsCase ? [.. chars.Select(SwapCase)] : chars);
    }

    private char SwapCase(char character)
    {
        var swapped = OtherCase(character);
        return IsAllowed(swapped) ? swapped : character;
    }

    private sealed record Parts(StringStrategy Strategy);

    private int WidthOf(ulong number)
    {
        return number <= lastNarrow ? 1 : 2;
    }

    private ulong[] ToNumbers(string text)
    {
        return [.. text.Select(character => toNumber(character)!.Value)];
    }

    /// <summary>
    /// Sometimes repeats a text that was drawn before with the same limits, as it was, in another case, or only the start of it.
    /// Two random texts almost never have anything in common, and code that looks for a text or for duplicates needs that.
    /// </summary>
    private ulong[]? RepeatEarlier(ConjectureData data)
    {
        if (data.ChooseEarlier(IRNodeKind.StringLength, minLength, maxLength) is not { } index)
        {
            return null;
        }

        List<ulong> numbers = [];
        for (var left = (int)data.IRNodes[index].Value; left > 0; left -= WidthOf(numbers[^1]))
        {
            index++;
            if (index >= data.NodeCount || data.IRNodes[index] is not { Kind: IRNodeKind.StringChar } node || node.Min != first || node.Max > last)
            {
                return null;
            }

            numbers.Add(node.Value);
        }

        var random = data.EdgeCaseRandom!;
        return numbers.Count == 0 ? null : random.Below(8) switch
        {
            < 3 => [.. numbers],
            3 => [.. numbers.Select(SwapCase)],
            4 => [SwapCase(numbers[0]), .. numbers.Skip(1)],
            5 => [.. numbers.Take(random.Below(numbers.Count))],
            6 => [.. numbers, numbers[random.Below(numbers.Count)]],
            _ => null,
        };
    }

    private ulong SwapCase(ulong number)
    {
        if (number > lastNarrow)
        {
            return number;
        }

        return toNumber(OtherCase((char)toCharacter(number))) ?? number;
    }

    private static char OtherCase(char character)
    {
        return char.IsUpper(character) ? char.ToLowerInvariant(character) : char.ToUpperInvariant(character);
    }

    /// <summary>Characters are numbers in compiled code, so this takes every number that can be one.</summary>
    private IEnumerable<Constant<string>> FindParts(CodeConstants constants)
    {
        return constants.Strings.Select(static c => (Text: c.Key, Depth: c.Value))
            .Concat(constants.Integers.Where(static c => c.Key is > 0 and <= char.MaxValue).Select(static c => (Text: ((char)c.Key).ToString(), Depth: c.Value)))
            .Where(part => (ulong)part.Text.Length <= maxLength && part.Text.All(IsAllowed))
            .Select(static part => new Constant<string>(part.Text, CodeConstants.IdOf(part.Text), part.Depth));
    }

    private IEnumerable<Constant<string>> FindConstants(CodeConstants constants)
    {
        return constants.Strings
            .Where(c => !string.IsNullOrWhiteSpace(c.Key) && (ulong)c.Key.Length >= minLength && (ulong)c.Key.Length <= maxLength && c.Key.All(IsAllowed))
            .Select(c => new Constant<string>(c.Key, CodeConstants.IdOf(c.Key), c.Value));
    }

    private bool IsAllowed(char character)
    {
        return toNumber(character) is { } number && number >= first && number <= lastNarrow;
    }

    private Content ChooseContent(IRandom? random)
    {
        return random?.Below(32) switch
        {
            0 when whiteSpace.Length > 0 => Content.WhiteSpace,
            1 or 2 => Content.OneCharacter,
            < 10 when lastPlain is not null => Content.Wide,
            < 14 when lastPlain is not null => Content.Plain,
            < 18 when lastNarrow is not null => Content.FromCode,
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