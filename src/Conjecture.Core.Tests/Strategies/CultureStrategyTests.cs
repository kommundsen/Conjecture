// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Globalization;

using Conjecture.Core;
using Conjecture.Core.Internal;

namespace Conjecture.Core.Tests.Strategies;

public class CultureStrategyTests
{
    private static ConjectureData MakeData(ulong seed = 42UL) =>
        ConjectureData.ForGeneration(new SplittableRandom(seed));

    [Fact]
    public void Cultures_GeneratesNonNullValues()
    {
        var strategy = Strategy.Cultures();
        var data = MakeData();

        for (var i = 0; i < 100; i++)
        {
            var value = strategy.Generate(data);
            Assert.True(value is not null);
        }
    }

    [Fact]
    public void Cultures_WithNeutralCulturesFilter_ExcludesSpecificCultures()
    {
        var strategy = Strategy.Cultures(CultureTypes.NeutralCultures);
        var data = MakeData();
        var expected = CultureInfo.GetCultures(CultureTypes.NeutralCultures);
        HashSet<string> expectedNames = [.. expected.Select(c => c.Name)];

        for (var i = 0; i < 200; i++)
        {
            var value = strategy.Generate(data);
            if (value.Name == CultureInfo.InvariantCulture.Name)
            {
                continue;
            }

            Assert.True(expectedNames.Contains(value.Name),
                $"Expected only neutral cultures but got: {value.Name}");
        }
    }

    [Fact]
    public async Task Cultures_ShrinksTowardInvariantCulture()
    {
        var strategy = Strategy.Cultures();
        ConjectureSettings settings = new() { MaxExamples = 200, Seed = 1UL };

        var result = await TestRunner.Run(settings, data =>
        {
            var culture = strategy.Generate(data);
            throw new Exception($"always fails: {culture.Name}");
        });

        Assert.False(result.Passed);
        var replay = ConjectureData.ForRecord(result.Counterexample!);
        var shrunk = strategy.Generate(replay);
        Assert.Equal(CultureInfo.InvariantCulture, shrunk);
    }

    [Fact]
    public void Cultures_DefaultIncludesInvariantCulture()
    {
        var strategy = Strategy.Cultures();
        var data = MakeData();
        var found = false;

        for (var i = 0; i < 20000; i++)
        {
            var value = strategy.Generate(data);
            if (value.Equals(CultureInfo.InvariantCulture))
            {
                found = true;
                break;
            }
        }

        Assert.True(found, "InvariantCulture was not produced in 20000 draws from Cultures()");
    }

    [Fact]
    public void Cultures_DeterministicWithSeed()
    {
        var strategy = Strategy.Cultures();

        var results1 = Enumerable.Range(0, 20)
            .Select(_ => strategy.Generate(MakeData(99UL)).Name)
            .ToList();
        var results2 = Enumerable.Range(0, 20)
            .Select(_ => strategy.Generate(MakeData(99UL)).Name)
            .ToList();

        Assert.Equal(results1, results2);
    }
}