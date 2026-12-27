// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Text.RegularExpressions;

namespace Conjecture.Core.Tests.Internal;

public sealed class EscapeRangesTests
{
    private static readonly RegexStrategyOptions Full = new() { UnicodeCoverage = UnicodeCoverage.Full };

    [Theory]
    [InlineData(@"^\d$")]
    [InlineData(@"^\w$")]
    [InlineData(@"^\s$")]
    [InlineData(@"^[\d]$")]
    [InlineData(@"^[\w-]$")]
    [InlineData(@"^[\p{L}]$")]
    [InlineData(@"^[^\W\d_]$")]
    public void Matching_Full_UsesAllOfUnicode(string pattern)
    {
        var samples = Strategy.Matching(pattern, Full).WithSeed(1).Sample(200);

        Assert.All(samples, s => Assert.Matches(pattern, s));
        Assert.Contains(samples, static s => s[0] > '\u007F');
    }

    [Theory]
    [InlineData(@"^\d$")]
    [InlineData(@"^\w$")]
    [InlineData(@"^\s$")]
    [InlineData(@"^[\w-]$")]
    [InlineData(@"^[\p{L}\d]$")]
    public void Matching_Ascii_UsesOnlyAscii(string pattern)
    {
        var samples = Strategy.Matching(pattern).WithSeed(1).Sample(200);

        Assert.All(samples, s => Assert.Matches(pattern, s));
        Assert.All(samples, static s => Assert.True(s[0] <= '\u007F'));
    }

    [Theory]
    [InlineData(@"^.{1,9}$")]
    [InlineData(@"^[^a]{1,9}$")]
    [InlineData(@"^\D{1,9}$")]
    [InlineData(@"^\W{1,9}$")]
    [InlineData(@"^\S{1,9}$")]
    [InlineData(@"^\P{L}{1,9}$")]
    [InlineData(@"^(?=.*[A-Z])(?=.*\d).{4,9}")]
    [InlineData(@"^(?=[^a])")]
    public void Matching_Ascii_UsesOnlyPrintableAscii(string pattern)
    {
        var samples = Strategy.Matching(pattern).WithSeed(1).Sample(200);

        Assert.All(samples, s => Assert.Matches(pattern, s));
        Assert.All(samples, static s => Assert.All(s, static c => Assert.InRange(c, ' ', '~')));
    }

    [Theory]
    [InlineData(@"^[æøå]$")]
    [InlineData(@"^[^\x00-\x7F]$")]
    [InlineData(@"^\p{IsGreek}$")]
    [InlineData(@"^\p{Cc}$")]
    public void Matching_AsciiButNothingPrintableMatches_StillMatches(string pattern)
    {
        Assert.All(Strategy.Matching(pattern).WithSeed(1).Sample(200), s => Assert.Matches(pattern, s));
    }

    [Theory]
    [InlineData(@"^\d{4}$")]
    [InlineData(@"^.{4}$")]
    [InlineData(@"^\P{L}{4}$")]
    public void Matching_Full_HalfOfTheStringsAreAsciiAndNoneIsInvalid(string pattern)
    {
        var samples = Strategy.Matching(pattern, Full).WithSeed(1).Sample(400);

        Assert.InRange(samples.Count(static s => s.All(char.IsAscii)), 140, 260);
        Assert.DoesNotContain(samples, static s => s.Any(char.IsSurrogate));
    }

    [Fact]
    public void NotMatching_Ascii_UsesOnlyPrintableAscii()
    {
        Assert.All(Strategy.NotMatching(".{3}").WithSeed(1).Sample(200), static s => Assert.All(s, static c => Assert.InRange(c, ' ', '~')));
    }

    // Most of the characters that \W must not give are outside ASCII, whatever the coverage is.
    [Theory]
    [InlineData(@"^\W{9}$")]
    [InlineData(@"^\D{9}$")]
    [InlineData(@"^\S{9}$")]
    [InlineData(@"^[^\w]{9}$")]
    [InlineData(@"^[^\p{L}]{9}$")]
    [InlineData(@"^[\W\d]{9}$")]
    [InlineData(@"^[\P{L}]{9}$")]
    public void Matching_NegatedEscape_AlwaysMatches(string pattern)
    {
        Assert.All(Strategy.Matching(pattern).WithSeed(1).Sample(300), s => Assert.Matches(pattern, s));
        Assert.All(Strategy.Matching(pattern, Full).WithSeed(1).Sample(300), s => Assert.Matches(pattern, s));
    }

    [Fact]
    public void Matching_EcmaScript_UsesOnlyAsciiForShorthands()
    {
        Regex regex = new(@"^[\w\d\s]\w\d\s$", RegexOptions.ECMAScript);

        Assert.All(Strategy.Matching(regex, Full).WithSeed(1).Sample(200), s => Assert.Matches(regex, s));
    }

    [Fact]
    public void Matching_IgnoreCaseAndFull_AlwaysMatches()
    {
        Regex regex = new(@"^[\w][ß-öa-z]$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        Assert.All(Strategy.Matching(regex, Full).WithSeed(1).Sample(500), s => Assert.Matches(regex, s));
    }

    [Theory]
    [InlineData(@"^\u00E6\x41$", "æA")]
    [InlineData(@"^\a\e\v\f\cA\0\033$", "\a\e\v\f\u0001\0\e")]
    [InlineData(@"\A\Gab\z", "ab")]
    [InlineData(@"^[\u00E6][\x41][\b]$", "æA\b")]
    [InlineData(@"^\.\\\-$", @".\-")]
    public void Matching_CharacterEscape_GivesTheCharacter(string pattern, string expected)
    {
        Assert.Matches(pattern, expected);
        Assert.All(Strategy.Matching(pattern).WithSeed(1).Sample(10), s => Assert.Equal(expected, s));
    }

    [Theory]
    [InlineData(@"^[\u00E0-\u00FF]$")]
    [InlineData(@"^[a-\x7A]$")]
    [InlineData(@"^[+-\]]$")]
    [InlineData(@"^[^\x00-\u00FF]$")]
    public void Matching_EscapeInARange_AlwaysMatches(string pattern)
    {
        var samples = Strategy.Matching(pattern).WithSeed(1).Sample(200);

        Assert.All(samples, s => Assert.Matches(pattern, s));
        Assert.True(samples.Distinct().Count() > 10);
    }
}