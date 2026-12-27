// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Text;

namespace Conjecture.Core.Tests.Strategies;

public sealed class DefaultStringTests
{
    private static readonly ConjectureSettings Settings = new() { Seed = 1, SaveExamples = false, ExplainFailures = false };

    [Fact]
    public void Strings_Default_MixesAsciiWithLettersAndEmoji()
    {
        var samples = Strategy.Strings(minLength: 1).WithSeed(1).Sample(400);

        Assert.InRange(samples.Count(static s => s.All(char.IsAscii)), 140, 260);
        Assert.Contains(samples, static s => s.Any(static c => !char.IsAscii(c) && char.IsLetter(c)));
        Assert.Contains(samples, static s => s.EnumerateRunes().Any(static r => Rune.GetUnicodeCategory(r) == System.Globalization.UnicodeCategory.OtherSymbol));
        Assert.All(samples, static s => Assert.All(s.EnumerateRunes(), static r => Assert.True(
            r != Rune.ReplacementChar && (r.Value is >= 32 and <= 126 or '\n' or '\r' or '\t' || Rune.IsLetter(r) || r.Value > 0xFFFF))));
        Assert.All(samples, static s => Assert.InRange(s.Length, 1, 20));
    }

    [Theory]
    [InlineData(null, 126)]
    [InlineData(32, null)]
    [InlineData(32, 126)]
    public void Strings_WithACodepoint_StaysInTheRange(int? min, int? max)
    {
        var samples = Strategy.Strings(minCodePoint: min, maxCodePoint: max).WithSeed(1).Sample(300);

        Assert.All(samples, static s => Assert.All(s, static c => Assert.InRange(c, ' ', '~')));
    }

    [Fact]
    public void Strings_OnlyAMinimumAboveAscii_GoesOnToTheEndOfUnicode()
    {
        Assert.All(Strategy.Strings(2, 8, minCodePoint: 0x1F600).WithSeed(1).Sample(100), static s => Assert.All(s.EnumerateRunes(), static r => Assert.True(r.Value >= 0x1F600)));
        Assert.All(Strategy.Strings(maxCodePoint: 9).WithSeed(1).Sample(100), static s => Assert.All(s, static c => Assert.InRange(c, '\0', '\t')));
    }

    [Fact]
    public void Strings_OfCharacters_HaveOnlyThose()
    {
        var control = Strategy.Strings(StringCharacters.WithControl).WithSeed(1).Sample(500);

        Assert.InRange(control.Count(static s => s.Any(char.IsControl)), 100, 350);
        Assert.Contains(control, static s => s.Contains('\0'));
        Assert.Contains(control, static s => s.Contains('\n'));
        Assert.Contains(control, static s => s.Contains('é'));
        Assert.Equal(Strategy.Strings().WithSeed(1).Sample(100), Strategy.Strings(StringCharacters.Text).WithSeed(1).Sample(100));
        Assert.DoesNotContain(Strategy.Strings(StringCharacters.Printable).WithSeed(1).Sample(500), static s => s.Any(char.IsControl));
        Assert.All(Strategy.Strings(StringCharacters.PrintableAscii, 3, 5).WithSeed(1).Sample(100), static s => Assert.Matches("^[ -~]{3,5}$", s));
        Assert.Throws<ArgumentOutOfRangeException>(static () => Strategy.Strings((StringCharacters)9));
    }

    [Fact]
    public async Task Strings_WithControl_ShrinkToOneOnlyWhenItMatters()
    {
        Assert.Contains("value = \"\\0\"", await Fail(Strategy.Strings(StringCharacters.WithControl), static s => !s.Contains('\0')));
        Assert.Contains("value = \"     \"", await Fail(Strategy.Strings(StringCharacters.WithControl), static s => s.Length < 5));
    }

    [Fact]
    public async Task Strings_Default_FindCodeThatCutsAnEmojiInHalf()
    {
        for (var seed = 1UL; seed <= 5; seed++)
        {
            await Assert.ThrowsAsync<PropertyFailedException>(() => Property.ForAll(
                Strategy.Strings(),
                static s => s.Length <= 10 || !char.IsHighSurrogate(s[9]),
                Settings with { Seed = seed, MaxExamples = 1000 },
                TestContext.Current.CancellationToken));
        }
    }

    [Fact]
    public async Task Strings_Default_ShrinkToAsciiWhenThatFailsToo()
    {
        Assert.Contains("value = \"     \"", await Fail(Strategy.Strings(), static s => s.Length < 5));
    }

    [Fact]
    public async Task Strings_Default_ShrinkToTheSimplestLetter()
    {
        Assert.Contains("value = \"é\"", await Fail(Strategy.Strings(), static s => s.All(char.IsAscii)));
    }

    [Fact]
    public async Task Strings_Default_FindCodeThatForgetsLineBreaks()
    {
        Assert.Contains("value = \"\\n\"", await Fail(Strategy.Strings(), static s => !s.Contains('\n')));
        Assert.Contains("value = \"\\t\"", await Fail(Strategy.Strings(), static s => s.Trim(' ').Length == s.Trim().Length || !s.Contains('\t')));
    }

    /// <summary>The simplest character has another role in these, so the emoji can't just become that one.</summary>
    [Fact]
    public async Task Strings_RepeatedEmoji_ShrinkToAscii()
    {
        for (var seed = 1UL; seed <= 40; seed++)
        {
            var visible = await Fail(Strategy.Strings(), static s => IsDistinct(s.EnumerateRunes().Where(static r => !Rune.IsWhiteSpace(r))), seed);
            Assert.Contains("value = \"!!\"", visible);

            var apart = await Fail(Strategy.Strings(), static s => !RepeatsWithAnotherBetween([.. s.EnumerateRunes()]), seed);
            Assert.True(apart.Contains("value = \"! !\"") || apart.Contains("value = \" ! \""), apart);
        }

        static bool IsDistinct(IEnumerable<Rune> runes)
        {
            return runes.Distinct().Count() == runes.Count();
        }

        static bool RepeatsWithAnotherBetween(Rune[] runes)
        {
            return Enumerable.Range(0, Math.Max(0, runes.Length - 2)).Any(i => runes[i] == runes[i + 2] && runes[i] != runes[i + 1]);
        }
    }

    [Fact]
    public async Task Strings_BugThatNeedsTwoEmoji_KeepsThem()
    {
        Assert.Contains("value = \"😀😀\"", await Fail(Strategy.Strings(), static s => s.EnumerateRunes().Count(static r => r.Value > 0xFFFF) < 2));
    }

    [Theory]
    [InlineData(300, 0x0)]
    [InlineData(301, 0x10000)]
    public async Task Strings_LongUnicode_ShrinkInFewRuns(int length, int needed)
    {
        var runs = 0;
        var last = "";
        var strategy = Strategy.Strings(0, 400, minCodePoint: 0, maxCodePoint: 0x10FFFF);

        await Fail(strategy, s =>
        {
            runs++;
            var fails = s.Length >= length && s.EnumerateRunes().Any(r => r.Value >= needed);
            last = fails ? s : last;
            return !fails;
        });

        Assert.Equal(length, last.Length);
        Assert.Equal(needed == 0 ? 0 : 1, last.EnumerateRunes().Count(static r => r.Value > 0));
        Assert.InRange(runs, 1, 5_000);
    }

    private static async Task<string> Fail(Strategy<string> strategy, Func<string, bool> property, ulong seed = 1)
    {
        var failure = await Assert.ThrowsAsync<PropertyFailedException>(() => Property.ForAll(strategy, property, Settings with { Seed = seed }, TestContext.Current.CancellationToken));
        return failure.Message;
    }
}