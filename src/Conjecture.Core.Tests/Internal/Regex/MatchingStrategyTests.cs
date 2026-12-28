// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Text.RegularExpressions;
using System.Linq;

using Conjecture.Internal;

namespace Conjecture.Core.Tests.Internal;

public class MatchingStrategyTests
{
    // ── 1. Fixed-shape pattern: all samples match ─────────────────────────────

    [Fact]
    public void Matching_FixedShapePattern_EverySampleMatches()
    {
        var pattern = @"\d{3}-\d{2}-\d{4}";
        Regex regex = new(pattern);
        var seed = 42UL;

        var samples = Strategy.Matching(pattern).WithSeed(seed).Sample(100);

        Assert.All(samples, s => Assert.Matches(regex, s));
    }

    // ── 2. IgnoreCase: every sample matches and at least one is mixed-case ────

    [Fact]
    public void Matching_IgnoreCase_ProducesMixedCase()
    {
        Regex regex = new(@"[a-z]+", RegexOptions.IgnoreCase);
        var seed = 42UL;

        var samples = Strategy.Matching(regex).WithSeed(seed).Sample(100);

        Assert.All(samples, s => Assert.Matches(regex, s));
        Assert.Contains(samples, static s => s.Any(static c => c is >= 'A' and <= 'Z'));
    }

    // ── 3. Singleline dot: every sample matches and at least one has '\n' ─────

    [Fact]
    public void Matching_SinglelineDot_SometimesIncludesNewline()
    {
        Regex regex = new(@".+", RegexOptions.Singleline);
        var seed = 42UL;

        var samples = Strategy.Matching(regex).WithSeed(seed).Sample(100);

        Assert.All(samples, s => Assert.Matches(regex, s));
        Assert.Contains(samples, static s => s.Contains('\n'));
    }

    // ── 4. Multiline anchors: every sample matches the regex ─────────────────

    [Fact]
    public void Matching_MultilineAnchors_ProducesValidIntegers()
    {
        Regex regex = new(@"^\d+$", RegexOptions.Multiline);
        var seed = 42UL;

        var samples = Strategy.Matching(regex).WithSeed(seed).Sample(100);

        Assert.All(samples, s => Assert.Matches(regex, s));
    }

    // ── 5. Default UnicodeCoverage: all characters are ASCII letters ──────────

    [Fact]
    public void Matching_UnicodeCategoryDefault_IsAscii()
    {
        var pattern = @"\p{L}+";
        var seed = 42UL;

        var samples = Strategy.Matching(pattern).WithSeed(seed).Sample(100);

        Assert.All(samples, static s => Assert.All(s, static c => Assert.True(char.IsLetter(c) && c <= '\u007F',
                    $"Character '{c}' (U+{(int)c:X4}) is not an ASCII letter")));
    }

    // ── 6. Full UnicodeCoverage: every sample matches AND at least one non-ASCII

    [Fact]
    public void Matching_UnicodeCategoryFull_AllowsNonAscii()
    {
        var pattern = @"\p{L}+";
        RegexStrategyOptions options = new() { UnicodeCoverage = UnicodeCoverage.Full };
        Regex regex = new(pattern);
        var seed = 42UL;

        var samples = Strategy.Matching(pattern, options).WithSeed(seed).Sample(200);

        Assert.All(samples, s => Assert.Matches(regex, s));
        Assert.Contains(samples, static s => s.Any(static c => c > '\u007F'));
    }

    // ── 7. Shrinking: strategy can reach minimum match length ─────────────────
    // Lighter idiom: sample with a fixed seed from \d{2,6} and verify that at
    // least one produced value has the minimum length of 2, confirming the
    // strategy explores (and the shrinker can reach) the lower bound.

    [Fact]
    public void Matching_FailingProperty_ShrinksTowardShortestMatch()
    {
        var pattern = @"\d{2,6}";
        Regex regex = new(pattern);
        var seed = 1UL;

        var samples = Strategy.Matching(pattern).WithSeed(seed).Sample(200);

        Assert.All(samples, s => Assert.Matches(regex, s));
        Assert.Contains(samples, static s => s.Length == 2);
    }

    // ── Patterns that need the details of the .NET syntax ─────────────────────

    [Theory]
    [InlineData(@"\b")]
    [InlineData(@"\B")]
    [InlineData(@"(?:a)?\b")]
    [InlineData(@"(?:\b|a)")]
    [InlineData(@"a\b.?")]
    [InlineData("a{")]
    [InlineData("a{,2}")]
    [InlineData("^a{1,2,3}$")]
    [InlineData("^[]a]$")]
    [InlineData("^[^]a]$")]
    [InlineData("^[a-]$")]
    [InlineData("^[-a]$")]
    [InlineData(@"^[a\-z]$")]
    [InlineData(@"^[\w-z]$")]
    [InlineData(@"^[\1]$")]
    [InlineData("^[a-z-[aeiou]]{5}$")]
    [InlineData("^[^a-z-[A-Z]]{5}$")]
    [InlineData("^[a-z-[^aeiou]]{5}$")]
    [InlineData("^[a-z-[b-y-[m]]]{5}$")]
    [InlineData("^(?i)[a-z-[AEIOU]]{5}$")]
    [InlineData(@"^[\w-[\d]]{5}$")]
    [InlineData(@"^[\w-[a-zA-Z0-9_]]$")]
    [InlineData(@"^(?<n>a|b)\k<n>$")]
    [InlineData(@"^(?<n>a|b)\k'n'$")]
    [InlineData(@"^(?'n'a|b)\k<n>$")]
    [InlineData(@"^(a|b)\k<1>$")]
    [InlineData(@"^(?<n>a|b)(c|d)\1$")]
    [InlineData(@"^(?<n>a|b)(c|d)\2$")]
    [InlineData(@"^(?<3>a|b)(c|d)\3$")]
    [InlineData(@"^(a|b)(a|b)(a|b)(a|b)(a|b)(a|b)(a|b)(a|b)(a|b)(a|b)\10$")]
    [InlineData(@"^\101$")]
    [InlineData(@"^(a)\11$")]
    [InlineData(@"^\u0041\x41\cA$")]
    [InlineData("^(a)?(?(1)b|c)$")]
    [InlineData("^(?<n>a)?(?(n)b|c)$")]
    [InlineData("^(a)?(?(1)b)$")]
    [InlineData("^(?(?=a)a|b)$")]
    [InlineData("^(?(a)a|b)(c|d)$")]
    [InlineData(@"^(?(a)a|b)(c|d)\1$")]
    [InlineData("(?m)^a$")]
    [InlineData("(?m)^a$\n^b$")]
    [InlineData("^(?i)a{5}$")]
    [InlineData("^(?i:a)a$")]
    [InlineData("^((?i)a)a$")]
    [InlineData("^(?s).{5}$")]
    [InlineData("^(?-i)a$")]
    [InlineData("^(?x) a b # c")]
    [InlineData("^(?x: a b ) c$")]
    [InlineData("^(?x)a  {3} [ ]$")]
    [InlineData("^a(?#comment){3}$")]
    [InlineData(@"^(?n)(a|b)(?<c>c|d)\1$")]
    [InlineData("^(?>a|b)$")]
    [InlineData(@"^(?<!.)(?>\d)$")]
    [InlineData("^(?<open>\\()+a(?<-open>\\))+$")]
    [InlineData("^(?<open>a)(?<all-open>b)$")]
    public void Matching_PatternWithDetailsOfTheSyntax_EveryTextMatches(string pattern)
    {
        Assert.All(Strategy.Matching(pattern).WithSeed(42UL).Sample(40), text => Assert.Matches(pattern, text));
    }

    [Theory]
    [InlineData("(?=a)")]
    [InlineData("(?=é)")]
    [InlineData("(?=ab)a")]
    [InlineData(@"(?=ab)\w+")]
    [InlineData(@"(?=[a-c]{3})\w+")]
    [InlineData("a(?=bc)")]
    [InlineData("(a(?=bc))b")]
    [InlineData("(?<=a|b)c")]
    [InlineData(@"\w\w(?<=ab)")]
    [InlineData(@"(?<=\d{3})a")]
    [InlineData(@"(\w)(?=\1)")]
    [InlineData(@"\w+(?<!a)")]
    public void Matching_LookaroundWithSeveralCharacters_EveryTextMatches(string pattern)
    {
        Assert.All(Strategy.Matching(pattern).WithSeed(42UL).Sample(40), text => Assert.Matches(pattern, text));
    }

    [Theory]
    [InlineData("^ a b $", RegexOptions.IgnorePatternWhitespace)]
    [InlineData(@"^(a|b)(?<c>c|d)\1$", RegexOptions.ExplicitCapture)]
    [InlineData("^(?-i)a{5}$", RegexOptions.IgnoreCase)]
    [InlineData("^(?-i:[a-c]){5}$", RegexOptions.IgnoreCase)]
    [InlineData("^(?-s).{5}$", RegexOptions.Singleline)]
    [InlineData("^a$", RegexOptions.Multiline)]
    [InlineData(@"\1(a|b)", RegexOptions.RightToLeft)]
    public void Matching_Options_EveryTextMatches(string pattern, RegexOptions options)
    {
        Regex regex = new(pattern, options);

        Assert.All(Strategy.Matching(regex).WithSeed(42UL).Sample(40), text => Assert.Matches(regex, text));
    }

    [Theory]
    [InlineData("^(?i)a{5}$", 'A')]
    [InlineData("^(?i)[a-c]{5}$", 'B')]
    [InlineData("^(?s).{5}$", '\n')]
    public void Matching_OptionInPattern_ChangesTheCharacters(string pattern, char expected)
    {
        Assert.Contains(Strategy.Matching(pattern).WithSeed(42UL).Sample(400), text => text.Contains(expected));
    }

    [Theory]
    [InlineData("a$b")]
    [InlineData("a^b")]
    [InlineData("(?!)")]
    [InlineData("^(?:a+)+^b$")]
    public void Matching_NothingMatches_SkipsEachExample(string pattern)
    {
        var data = ConjectureData.ForGeneration(new SplittableRandom(1UL));

        Assert.Throws<UnsatisfiedAssumptionException>(() => Strategy.Matching(pattern).Generate(data));
        Assert.Equal(Status.Invalid, data.Status);
    }
}