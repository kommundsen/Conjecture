// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text.RegularExpressions;

using Conjecture.Internal;

namespace Conjecture.Core.Tests.Internal;

public sealed class ReDoSStringsTests
{
    private const ulong Seed = 42UL;
    private const int SampleSize = 200;

    // ── 1. Known-vulnerable — nested quantifier ───────────────────────────────

    [Fact]
    public void ReDoSStrings_NestedQuantifier_FindsTimingViolatingInput()
    {
        var pattern = @"(a+)+$";
        Regex slowRegex = new(pattern, RegexOptions.None, TimeSpan.FromMilliseconds(10));
        var strategy = Strategy.ReDoSStrings(pattern, maxMatchMilliseconds: 5);

        var samples = strategy.WithSeed(Seed).Sample(SampleSize);

        Assert.Contains(samples, s =>
        {
            try { slowRegex.IsMatch(s); return false; }
            catch (RegexMatchTimeoutException) { return true; }
        });
    }

    // ── 2. Known-vulnerable — alternation loop ────────────────────────────────

    [Fact]
    public void ReDoSStrings_AlternationLoop_FindsTimingViolatingInput()
    {
        var pattern = @"([a-zA-Z]+)*$";
        Regex slowRegex = new(pattern, RegexOptions.None, TimeSpan.FromMilliseconds(10));
        var strategy = Strategy.ReDoSStrings(pattern, maxMatchMilliseconds: 5);

        var samples = strategy.WithSeed(Seed).Sample(SampleSize);

        Assert.Contains(samples, s =>
        {
            try { slowRegex.IsMatch(s); return false; }
            catch (RegexMatchTimeoutException) { return true; }
        });
    }

    // ── 3. Known-vulnerable — nested alternation ──────────────────────────────

    [Fact]
    public void ReDoSStrings_NestedAlternation_FindsTimingViolatingInput()
    {
        var pattern = @"(a|aa)+$";
        Regex slowRegex = new(pattern, RegexOptions.None, TimeSpan.FromMilliseconds(10));
        var strategy = Strategy.ReDoSStrings(pattern, maxMatchMilliseconds: 5);

        var samples = strategy.WithSeed(Seed).Sample(SampleSize);

        Assert.Contains(samples, s =>
        {
            try { slowRegex.IsMatch(s); return false; }
            catch (RegexMatchTimeoutException) { return true; }
        });
    }

    // ── 4. Safe regex — no spurious failures ──────────────────────────────────

    [Fact]
    public void ReDoSStrings_SafePattern_AllGeneratedStringsMatchPattern()
    {
        var pattern = @"^[a-z]+$";
        Regex regex = new(pattern);
        var strategy = Strategy.ReDoSStrings(pattern, maxMatchMilliseconds: 5);

        var samples = strategy.WithSeed(Seed).Sample(SampleSize);

        Assert.All(samples, s => Assert.Matches(regex, s));
    }

    // ── 5. NonBacktracking fallback — label ───────────────────────────────────

    [Fact]
    public void ReDoSStrings_NonBacktrackingRegex_LabelContainsNonBacktracking()
    {
        Regex regex = new("a+", RegexOptions.NonBacktracking);

        var strategy = Strategy.ReDoSStrings(regex, maxMatchMilliseconds: 5);

        Assert.Contains("non-backtracking", strategy.Label, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void ReDoSStrings_NonBacktrackingRegex_AllGeneratedStringsMatchPattern()
    {
        Regex regex = new("a+", RegexOptions.NonBacktracking);
        Regex verifyRegex = new("a+");
        var strategy = Strategy.ReDoSStrings(regex, maxMatchMilliseconds: 5);

        var samples = strategy.WithSeed(Seed).Sample(SampleSize);

        Assert.All(samples, s => Assert.Matches(verifyRegex, s));
    }

    // ── 6. Seeded run finds a timing-violating input ─────────────────────────

    [Fact]
    public void ReDoSStrings_NestedQuantifierSeededRun_FindsTimingViolatingInput()
    {
        var pattern = @"(a+)+$";
        Regex slowRegex = new(pattern, RegexOptions.None, TimeSpan.FromMilliseconds(5));
        var strategy = Strategy.ReDoSStrings(pattern, maxMatchMilliseconds: 5);

        var samples = strategy.WithSeed(Seed).Sample(SampleSize);

        string? counterexample = null;
        foreach (var s in samples)
        {
            try
            {
                slowRegex.IsMatch(s);
            }
            catch (RegexMatchTimeoutException)
            {
                counterexample = s;
                break;
            }
        }

        Assert.NotNull(counterexample);
    }
}