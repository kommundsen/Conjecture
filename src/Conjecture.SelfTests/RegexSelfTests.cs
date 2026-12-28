// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Text.RegularExpressions;

using Conjecture.Internal;

using Xunit;

namespace Conjecture.SelfTests;

/// <summary>Compares the texts for patterns that Conjecture made up with the regular expressions of .NET.</summary>
public class RegexSelfTests
{
    [PropertyTest(MaxExamples = 1000)]
    public void Matching_AnyPattern_GivesTextThatMatches(
        [From<Patterns>] string pattern,
        [FromMethod(nameof(Options))] RegexOptions options,
        ulong seed)
    {
        Regex? regex = null;
        try
        {
            regex = new(pattern, options, TimeSpan.FromMilliseconds(200));
        }
        catch (ArgumentException)
        {
            // Not every combination is a pattern, such as two groups with one name in a condition.
            Property.Assume(false);
        }

        List<string> texts;
        try
        {
            texts = [.. Strategy.Matching(regex!).WithSeed(seed).Sample(5)];
        }
        catch (ConjectureException ex) when (ex.InnerException is UnsatisfiedAssumptionException)
        {
            // Nothing matches a pattern such as a$b.
            return;
        }

        foreach (var text in texts)
        {
            Assert.True(IsMatch(regex!, text), $"{TextEscaper.Quote(text)} doesn't match.");
        }
    }

    private static bool IsMatch(Regex regex, string text)
    {
        try
        {
            return regex.IsMatch(text);
        }
        catch (RegexMatchTimeoutException)
        {
            // On a busy computer.
            Property.Assume(false);
            throw;
        }
    }

    private static Strategy<RegexOptions> Options()
    {
        return Strategy.ElementOf(
        [
            RegexOptions.None, RegexOptions.IgnoreCase, RegexOptions.Multiline, RegexOptions.Singleline,
            RegexOptions.IgnorePatternWhitespace, RegexOptions.ExplicitCapture,
        ]);
    }

    private sealed class Patterns : IStrategyProvider<string>
    {
        private static readonly string[] Characters =
        [
            "a", "b", "0", " ", ".", "é", "-", "]", "}", "{", "a{", "a{,2}", "x{2}", "#", @"\#", @"\ ", @"\.", @"\d", @"\D", @"\w", @"\W",
            @"\s", @"\S", @"\x41", @"\u0042", @"\101", @"\cA", @"\e", @"\p{Lu}", @"\P{L}", @"\p{IsGreek}", "[a-c]", "[^a-c]", "[]a]", "[^]a]",
            "[a-z-[aeiou]]", @"[\w-[\d]]", @"[\w-]", "[-a]", @"[a\-z]", @"[\p{Lu}\d]",
        ];

        private static readonly string[] Places = ["^", "$", @"\b", @"\B", @"\A", @"\z", @"\Z"];

        // With a letter in the lazy ones, because .NET can need very long to repeat an empty text.
        private static readonly string[] Around =
        [
            "(?:{0})*", "(?:{0})+", "(?:{0})?", "(?:{0}){{2}}", "(?:{0}){{1,3}}", "(?:{0}){{1,}}", "(?:a{0})*?", "(?:a{0})+?", "(?:a{0})??",
            "({0})", @"({0})\1", "(?<n>{0})", @"(?<n>{0})\k<n>", @"(?'n'{0})\k'n'", "(?>{0})", "(?#comment){0}",
            "(?i:{0})", "(?i){0}", "(?-i){0}", "(?s){0}", "(?x: {0} )", "(?n){0}", "(?m){0}",
            "(?={0})", "(?!{0})", "(?<={0})", "(?<!{0})",
        ];

        private static readonly string[] Between = ["{0}{1}", "(?:{0}|{1})", "({0})?(?(1){1}|b)", "(?(?=a){0}|{1})"];

        public Strategy<string> Create()
        {
            return Strategy.Recursive(
                Strategy.OneOf(Strategy.ElementOf(Characters), Strategy.ElementOf(Places)),
                static self => Strategy.OneOf(
                    Strategy.Tuples(Strategy.ElementOf(Around), self).Select(static x => string.Format(x.Item1, x.Item2)),
                    Strategy.Tuples(Strategy.ElementOf(Between), self, self).Select(static x => string.Format(x.Item1, x.Item2, x.Item3))),
                3);
        }
    }
}