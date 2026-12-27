// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using Conjecture;
using Conjecture.Internal;

using Xunit;

namespace Conjecture.SelfTests;

public class TargetingSelfTests
{
    // Strategy.Constant(0) draws no IR nodes per element, so the only IR node the HillClimber can
    // mutate is the list-size node — isolating size as the sole dimension of variation.
    private static readonly Strategy<List<int>> ListStrategy =
        Strategy.Lists(Strategy.Constant(0), 0, 100);

    [PropertyTest]
    public async Task HillClimbing_MonotoneScoredProperty_ScoreNeverRegressesBelowGenerationBest()
    {
        const ulong seed = 99UL;
        const int maxExamples = 100;
        const double targetingProportion = 0.5;
        var generationBudget = Math.Max(1, (int)(maxExamples * (1.0 - targetingProportion)));

        // Run generation-only phase with same seed and same generation budget to capture baseline.
        double generationBest = 0;
        ConjectureSettings genSettings = new()
        {
            MaxExamples = generationBudget,
            Seed = seed,
            UseTargeting = false,
            SaveExamples = false,
        };
        await TestRunner.Run(genSettings, data =>
        {
            var xs = ListStrategy.Generate(data);
            if (xs.Count > generationBest)
            {
                generationBest = xs.Count;
            }
        });

        ConjectureSettings targetSettings = new()
        {
            MaxExamples = maxExamples,
            Seed = seed,
            UseTargeting = true,
            TargetingProportion = targetingProportion,
            SaveExamples = false,
        };
        var result = await TestRunner.Run(targetSettings, data =>
        {
            var xs = ListStrategy.Generate(data);
            Property.Maximize(xs.Count);
        });

        Assert.True(result.Passed);
        var scores = result.TargetingScores!;
        Assert.NotNull(scores);
        var targetedScore = scores[scores.Keys.Single()];
        Assert.True(targetedScore >= generationBest,
            $"Targeting score {targetedScore} regressed below generation best {generationBest}");
    }

    [PropertyTest]
    public async Task TargetingPhase_ExampleCount_NeverExceedsBudget()
    {
        ConjectureSettings settings = new()
        {
            MaxExamples = 100,
            Seed = 42UL,
            UseTargeting = true,
            TargetingProportion = 0.5,
            SaveExamples = false,
        };
        var result = await TestRunner.Run(settings, data =>
        {
            var xs = ListStrategy.Generate(data);
            Property.Maximize(xs.Count);
        });

        Assert.True(result.Passed);
        Assert.True(result.ExampleCount <= settings.MaxExamples,
            $"ExampleCount {result.ExampleCount} exceeds MaxExamples {settings.MaxExamples}");
    }

    [PropertyTest]
    public async Task TargetingPhase_RecordedScores_AreAllFinite()
    {
        ConjectureSettings settings = new()
        {
            MaxExamples = 100,
            Seed = 1UL,
            UseTargeting = true,
            TargetingProportion = 0.5,
            SaveExamples = false,
        };
        var result = await TestRunner.Run(settings, data =>
        {
            var xs = ListStrategy.Generate(data);
            Property.Maximize(xs.Count);
        });

        Assert.True(result.Passed);
        var scores = result.TargetingScores!;
        Assert.NotNull(scores);
        foreach (var kvp in scores)
        {
            Assert.True(double.IsFinite(kvp.Value),
                $"Score for label '{kvp.Key}' is not finite: {kvp.Value}");
        }
    }
}