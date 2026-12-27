// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Text;

using Conjecture;
using Conjecture.Internal;

namespace Conjecture.Core.Tests.Strategies;

public sealed class StringStrategyUnicodeTests
{
    private static List<string> Generate(Strategy<string> strategy)
    {
        SplittableRandom rng = new(1UL);
        return [.. Enumerable.Range(0, 500).Select(_ => strategy.Generate(ConjectureData.ForGeneration(rng.Split())))];
    }

    private static bool IsValid(string text)
    {
        // EnumerateRunes replaces what isn't a character.
        return string.Concat(text.EnumerateRunes()) == text;
    }

    [Theory]
    [InlineData(0x1F600, 0x1F64F, 0, 10)]
    [InlineData(0x1F600, 0x1F64F, 3, 4)]
    [InlineData(0xFF00, 0x100FF, 5, 5)]
    [InlineData(0, 0x10FFFF, 0, 7)]
    [InlineData(0xD000, 0xE100, 1, 7)]
    [InlineData(0xD900, 0xE100, 1, 7)]
    [InlineData(0xD000, 0xD900, 1, 7)]
    public void Strings_AnyRange_GivesValidStringsInTheLimits(int minCodepoint, int maxCodepoint, int minLength, int maxLength)
    {
        var texts = Generate(Strategy.Strings(minLength, maxLength, minCodepoint, maxCodepoint));

        Assert.All(texts, text =>
        {
            Assert.True(IsValid(text));
            Assert.InRange(text.Length, minLength, maxLength);
            Assert.All(text.EnumerateRunes(), rune => Assert.InRange(rune.Value, minCodepoint, maxCodepoint));
        });
        Assert.Contains(texts, static text => text.Length > 0);
    }

    [Fact]
    public void Strings_FullRange_GivesCharactersAboveAndBelowTheSurrogates()
    {
        var runes = Generate(Strategy.Strings(minCodepoint: 0xD700, maxCodepoint: 0xE0FF)).SelectMany(static s => s.EnumerateRunes()).ToList();

        Assert.Contains(runes, static rune => rune.Value == 0xD7FF);
        Assert.Contains(runes, static rune => rune.Value == 0xE000);
        Assert.Contains(runes, static rune => rune.Value == 0xE0FF);
    }

    [Fact]
    public void Strings_AlphabetWithEmoji_KeepsItWhole()
    {
        var texts = Generate(Strategy.Strings(minLength: 1, maxLength: 5, alphabet: "a😀b"));

        Assert.All(texts, static text =>
        {
            Assert.InRange(text.Length, 1, 5);
            Assert.All(text.EnumerateRunes(), static rune => Assert.Contains(rune.ToString(), (string[])["a", "b", "😀"]));
        });
        Assert.Contains(texts, static text => text.Contains("😀"));
    }

    [Fact]
    public void Strings_OnlySurrogates_Throws()
    {
        Assert.Throws<ArgumentException>(static () => Strategy.Strings(minCodepoint: 0xD800, maxCodepoint: 0xDFFF));
    }

    [Fact]
    public void Strings_OnlyWideCharactersAndOddLength_Throws()
    {
        Assert.Throws<ArgumentException>(static () => Strategy.Strings(3, 3, 0x1F600, 0x1F64F));
        Assert.Throws<ArgumentException>(static () => Strategy.Strings(3, 3, alphabet: "😀"));
    }

    [Fact]
    public async Task Strings_FailsOnWideCharacter_ShrinksToOne()
    {
        var strategy = Strategy.Strings(maxCodepoint: 0x1F64F);
        var result = await TestRunner.Run(
            new() { Seed = 1UL, SaveExamples = false },
            data => Assert.DoesNotContain(strategy.Generate(data).EnumerateRunes(), static rune => rune.Value > char.MaxValue));

        Assert.False(result.Passed);
        Assert.Equal("\U00010000", strategy.Generate(ConjectureData.ForRecord(result.Counterexample!)));
    }
}