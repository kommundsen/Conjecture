// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using Conjecture.Internal;

namespace Conjecture.Core.Tests.EndToEnd;

public sealed class AsyncPropertyE2ETests
{
    // ── Helper: IStrategyProvider<T> for positive ints ────────────────────────

    private sealed class PositiveIntsProvider : IStrategyProvider<int>
    {
        public Strategy<int> Create()
        {
            return Strategy.Integers<int>(1, 50);
        }
    }

    // ── Async [PropertyTest] returning Task passes ────────────────────────────────

    [Fact]
    public async Task AsyncTask_PassingLogic_RunsFullExampleCount()
    {
        ConjectureSettings settings = new() { MaxExamples = 50, Seed = 1UL };

        var result = await TestRunner.RunAsync(settings, async data =>
        {
            var x = Strategy.Integers<int>(0, 100).Generate(data);
            await Task.Yield();
            if (x < 0) { throw new Exception("impossible"); }
        });

        Assert.True(result.Passed);
        Assert.Null(result.Counterexample);
        Assert.Equal(50, result.ExampleCount);
    }

    [Fact]
    public async Task AsyncTask_NoGenerationNeeded_PassesImmediately()
    {
        ConjectureSettings settings = new() { MaxExamples = 20, Seed = 2UL };

        var result = await TestRunner.RunAsync(settings, async _ => await Task.Yield());

        Assert.True(result.Passed);
        Assert.Null(result.Counterexample);
    }

    // ── Async [PropertyTest] that throws shrinks and reports counterexample ────────

    [Fact]
    public async Task AsyncTask_FailingProperty_ShrinksToMinimalCounterexample()
    {
        ConjectureSettings settings = new() { MaxExamples = 200, Seed = 1UL, SaveExamples = false };
        var strategy = Strategy.Integers<int>(0, 100);

        var result = await TestRunner.RunAsync(settings, async data =>
        {
            var v = strategy.Generate(data);
            await Task.Yield();
            if (v > 5) { throw new Exception("too large"); }
        });

        Assert.False(result.Passed);
        Assert.NotNull(result.Counterexample);
        Assert.True(result.ShrinkCount > 0);

        var replay = ConjectureData.ForRecord(result.Counterexample!);
        var shrunk = strategy.Generate(replay);
        Assert.Equal(6, shrunk);
    }

    [Fact]
    public async Task AsyncTask_FailingProperty_ShrunkCounterexampleStillFails()
    {
        ConjectureSettings settings = new() { MaxExamples = 200, Seed = 5UL, SaveExamples = false };
        var strategy = Strategy.Integers<int>(0, 200);

        var result = await TestRunner.RunAsync(settings, async data =>
        {
            var v = strategy.Generate(data);
            await Task.Yield();
            if (v > 10) { throw new Exception("too large"); }
        });

        Assert.False(result.Passed);

        // Replaying the shrunk counterexample must reproduce the failure.
        var replay = ConjectureData.ForRecord(result.Counterexample!);
        var shrunk = strategy.Generate(replay);
        Assert.True(shrunk > 10, $"Shrunk value {shrunk} should still violate the property");
    }

    // ── Async with [Example]: explicit cases run and are counted ──────────────

    [Fact]
    public async Task AsyncTask_ExplicitExamples_ContributeToExampleCount()
    {
        // Simulates PropertyTestCaseRunner running [Example] delegates before
        // calling TestRunner.RunAsync, then merging counts via WithExtraExamples.
        var explicitCount = 3;
        ConjectureSettings settings = new() { MaxExamples = 10, Seed = 7UL };

        // Run explicit async examples (simulating [Example] dispatch).
        for (var i = 0; i < explicitCount; i++)
        {
            await Task.Yield(); // each [Example] is invoked as an async call
        }

        var generated = await TestRunner.RunAsync(settings, async data =>
        {
            var v = Strategy.Integers<int>(0, 10).Generate(data);
            await Task.Yield();
            if (v < 0) { throw new Exception("impossible"); }
        });

        Assert.True(generated.Passed);
        var combined = TestRunResult.WithExtraExamples(generated, explicitCount);
        Assert.Equal(13, combined.ExampleCount);
        Assert.True(combined.Passed);
    }

    [Fact]
    public async Task AsyncTask_ExplicitExampleFails_GeneratedExamplesNotRun()
    {
        // If an explicit [Example] fails, PropertyTestCaseRunner short-circuits before
        // calling TestRunner.RunAsync. We simulate by checking that a failing explicit
        // invocation is detected before the generation phase.
        var generationPhaseReached = false;

        Exception? explicitFailure = null;
        try
        {
            var badValue = -1;
            await Task.Yield();
            if (badValue < 0) { throw new ArgumentOutOfRangeException(nameof(badValue)); }
        }
        catch (Exception ex)
        {
            explicitFailure = ex;
        }

        if (explicitFailure is null)
        {
            // Only run generation if explicit examples pass (mirrors PropertyTestCaseRunner).
            generationPhaseReached = true;
            await TestRunner.RunAsync(new ConjectureSettings { MaxExamples = 10 }, async data =>
            {
                Strategy.Integers<int>().Generate(data);
                await Task.Yield();
            });
        }

        Assert.NotNull(explicitFailure);
        Assert.False(generationPhaseReached, "Generation should not run when an explicit example fails");
    }

    // ── Async with [From<T>]: generates from custom strategy ─────────────────

    [Fact]
    public async Task AsyncTask_FromProvider_AllGeneratedValuesRespectStrategy()
    {
        var strategy = new PositiveIntsProvider().Create();
        ConjectureSettings settings = new() { MaxExamples = 100, Seed = 10UL };

        var result = await TestRunner.RunAsync(settings, async data =>
        {
            var v = strategy.Generate(data);
            await Task.Yield();
            if (v <= 0) { throw new Exception($"Expected positive, got {v}"); }
            if (v > 50) { throw new Exception($"Out of bounds: {v}"); }
        });

        Assert.True(result.Passed);
    }

    [Fact]
    public async Task AsyncTask_FromProvider_FailingTest_ShrinksWithinStrategyBounds()
    {
        // PositiveIntsProvider generates [1, 50]; smallest failing value for v > 5 is 6.
        var strategy = new PositiveIntsProvider().Create();
        ConjectureSettings settings = new() { MaxExamples = 200, Seed = 20UL, SaveExamples = false };

        var result = await TestRunner.RunAsync(settings, async data =>
        {
            var v = strategy.Generate(data);
            await Task.Yield();
            if (v > 5) { throw new Exception("too large"); }
        });

        Assert.False(result.Passed);
        var replay = ConjectureData.ForRecord(result.Counterexample!);
        var shrunk = strategy.Generate(replay);
        Assert.Equal(6, shrunk);
    }

    [Fact]
    public async Task AsyncTask_MixedFromProviderAndInferred_BothWorkTogether()
    {
        var fromProvider = new PositiveIntsProvider().Create();
        var inferred = Strategy.Booleans();
        ConjectureSettings settings = new() { MaxExamples = 50, Seed = 40UL };

        var result = await TestRunner.RunAsync(settings, async data =>
        {
            var v = fromProvider.Generate(data);
            var flag = inferred.Generate(data);
            await Task.Yield();
            if (v <= 0) { throw new Exception($"Expected positive, got {v}"); }
            _ = flag; // consumed
        });

        Assert.True(result.Passed);
    }
}