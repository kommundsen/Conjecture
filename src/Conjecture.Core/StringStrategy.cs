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

    // The characters to choose from. Those up to `lastNarrow` take one char, the others two.
    private readonly ulong first;
    private readonly ulong last;
    private readonly ulong? lastNarrow;
    private readonly Func<ulong, int> toCharacter;
    private readonly ulong[] special;
    private readonly ulong[] whiteSpace;

    // Whether the numbers stand for codepoints, and not for places in an alphabet.
    private readonly bool usesCodepoints;

    internal StringStrategy(int minLength = 0, int maxLength = 20, int minCodepoint = 32, int maxCodepoint = 126)
        : this(
            minLength,
            maxLength,
            Codepoints.ToNumber(minCodepoint),
            Codepoints.ToNumber(maxCodepoint + 1) - 1,
            minCodepoint <= char.MaxValue ? Codepoints.ToNumber(Math.Min(maxCodepoint, char.MaxValue) + 1) - 1 : null,
            Codepoints.FromNumber,
            CharacterEdgeCases.Between(minCodepoint, maxCodepoint),
            CharacterEdgeCases.WhiteSpaceBetween(minCodepoint, maxCodepoint))
    {
        usesCodepoints = true;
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
            index => alphabet.Characters[(int)index],
            [],
            [.. Enumerable.Range(0, alphabet.Characters.Length).Where(i => CharacterEdgeCases.IsWhiteSpace(alphabet.Characters[i]))])
    {
    }

    private StringStrategy(int minLength, int maxLength, ulong first, ulong last, ulong? lastNarrow, Func<ulong, int> toCharacter, int[] special, int[] whiteSpace)
    {
        this.minLength = (ulong)minLength;
        this.maxLength = (ulong)maxLength;
        this.first = first;
        this.last = last;
        this.lastNarrow = lastNarrow;
        this.toCharacter = toCharacter;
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
        var constant = usesCodepoints && !isWide && data.TryChooseConstant(this, static (strategy, constants) => strategy.FindConstants(constants), out var found) ? found : null;
        var chars = new char[(int)(data.NextStringLength(minCount, maxCount, (ulong?)constant?.Length ?? chosenCount) * size)];

        var content = ChooseContent(data.EdgeCaseRandom);
        ulong? previous = null;
        var starts = data.StartCollection(chars.Length / (int)size);
        for (var i = 0; i < chars.Length;)
        {
            var limit = i + 1 < chars.Length ? last : maxLast;
            var chosen = constant is not null && i < constant.Length
                ? Codepoints.ToNumber(constant[i])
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
            return !char.IsSurrogate(character) && Codepoints.ToNumber(character) >= first && Codepoints.ToNumber(character) <= lastNarrow;
        }
    }

    private Content ChooseContent(IRandom? random)
    {
        return random?.Below(32) switch
        {
            0 when whiteSpace.Length > 0 => Content.WhiteSpace,
            1 or 2 => Content.OneCharacter,
            _ => Content.Mixed,
        };
    }

    private ulong? ChooseCharacter(IRandom? random, Content content, ulong? previous)
    {
        return random is null ? null
            : content == Content.WhiteSpace ? whiteSpace[random.Below(whiteSpace.Length)]
            : previous is not null && (content == Content.OneCharacter || random.Below(16) == 0) ? previous
            : CharacterEdgeCases.Choose(random, first, last, special);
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