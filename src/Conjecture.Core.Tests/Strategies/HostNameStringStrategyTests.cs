// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

using Conjecture;
using Conjecture.Internal;

namespace Conjecture.Core.Tests.Strategies;

public class HostNameStringStrategyTests
{
    // --- Behaviour 1: all samples match DNS host shape ---

    [Fact]
    public void HostNameStrings_AllSamplesMatchHostShape()
    {
        var strategy = Strategy.HostNameStrings();
        Assert.All(strategy.WithSeed(42UL).Sample(200), host =>
        {
            var matchesMultiLabel = Regex.IsMatch(host, @"^[a-z0-9]+(\.[a-z0-9]+)*\.[a-z]{2,6}$");
            var matchesSingleLabel = Regex.IsMatch(host, @"^[a-z]{2,6}$");
            Assert.True(matchesMultiLabel || matchesSingleLabel,
                $"Host '{host}' does not match expected DNS shape");
        });
    }

    // --- Behaviour 2: default label count within [1, 3] ---

    [Fact]
    public void HostNameStrings_DefaultLabelCountWithinRange()
    {
        var strategy = Strategy.HostNameStrings();
        Assert.All(strategy.WithSeed(77UL).Sample(200), host =>
        {
            var labelCount = host.Split('.').Length;
            Assert.InRange(labelCount, 1, 3);
        });
    }

    // --- Behaviour 3: custom range respected ---

    [Fact]
    public void HostNameStrings_CustomRange_Respected()
    {
        var strategy = Strategy.HostNameStrings(2, 4);
        Assert.All(strategy.WithSeed(55UL).Sample(200), host =>
        {
            var labelCount = host.Split('.').Length;
            Assert.InRange(labelCount, 2, 4);
        });
    }

    // --- Behaviour 4: TLD label (final) has no digits ---

    [Fact]
    public void HostNameStrings_TldLabelHasNoDigits()
    {
        var strategy = Strategy.HostNameStrings();
        Assert.All(strategy.WithSeed(13UL).Sample(200), host =>
        {
            var labels = host.Split('.');
            var tld = labels[^1];
            Assert.Matches(@"^[a-z]+$", tld);
        });
    }

    // --- Behaviour 5: round-trips through UriBuilder.Host ---

    [Fact]
    public void HostNameStrings_RoundTripsThroughUriHost()
    {
        var strategy = Strategy.HostNameStrings();
        Assert.All(strategy.WithSeed(99UL).Sample(100), host =>
        {
            UriBuilder builder = new() { Host = host };
            Assert.Equal(host, builder.Host);
        });
    }

    // --- Behaviour 6: shrinks toward minimal ---

    [Fact]
    public async Task HostNameStrings_ShrinksTowardMinimal_SingleLabel()
    {
        var strategy = Strategy.HostNameStrings(minLabels: 1, maxLabels: 1);
        ConjectureSettings settings = new() { MaxExamples = 500, Seed = 1UL };

        var result = await TestRunner.Run(settings, data =>
        {
            var host = strategy.Generate(data);
            if (host.Length > 0)
            {
                throw new Exception("any host fails");
            }
        });

        Assert.False(result.Passed);
        var replay = ConjectureData.ForRecord(result.Counterexample!);
        var shrunk = strategy.Generate(replay);
        Assert.Equal(2, shrunk.Length);
        Assert.Matches(@"^[a-z]{2}$", shrunk);
    }

    [Fact]
    public async Task HostNameStrings_ShrinksTowardMinimal_DefaultRange()
    {
        var strategy = Strategy.HostNameStrings();
        ConjectureSettings settings = new() { MaxExamples = 500, Seed = 2UL };

        var result = await TestRunner.Run(settings, data =>
        {
            var host = strategy.Generate(data);
            if (host.Length > 0)
            {
                throw new Exception("any host fails");
            }
        });

        Assert.False(result.Passed);
        var replay = ConjectureData.ForRecord(result.Counterexample!);
        var shrunk = strategy.Generate(replay);
        // Deterministic minimum for default (minLabels=1, maxLabels=3) with seed=2
        Assert.Equal("aaa.aa", shrunk);
    }

    // --- Behaviour 7: invalid args throw ArgumentOutOfRangeException ---

    [Theory]
    [InlineData(0, 3)]
    [InlineData(3, 1)]
    public void HostNameStrings_InvalidArgs_Throw(int minLabels, int maxLabels)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Strategy.HostNameStrings(minLabels, maxLabels));
    }

    // --- Behaviour 8: deterministic with seed ---

    [Fact]
    public void HostNameStrings_DeterministicWithSeed()
    {
        var strategy = Strategy.HostNameStrings();
        var results1 = strategy.WithSeed(123UL).Sample(50);
        var results2 = strategy.WithSeed(123UL).Sample(50);
        Assert.Equal(results1, results2);
    }
}
