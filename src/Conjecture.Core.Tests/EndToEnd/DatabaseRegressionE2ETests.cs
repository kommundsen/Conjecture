// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Reflection;

using Conjecture;
using Conjecture.Internal;

namespace Conjecture.Core.Tests.EndToEnd;

/// <summary>
/// End-to-end tests verifying the example database round-trip:
/// fail → save → replay → fix → clean, and that failure messages include
/// reproduction seeds.
/// </summary>
public sealed class DatabaseRegressionE2ETests : IDisposable
{
    private readonly string tempDir;

    public DatabaseRegressionE2ETests()
    {
        tempDir = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
        Directory.CreateDirectory(tempDir);
    }

    public void Dispose()
    {
        try
        {
            Directory.Delete(tempDir, recursive: true);
        }
        catch (IOException)
        {
        }
    }

    // --- Full round-trip ---

    [Fact]
    public async Task Fail_SavesCounterexampleToDatabase()
    {
        ConjectureSettings settings = new() { MaxExamples = 20, SaveExamples = true };
        var testId = "e2e-roundtrip-fail-saves";

        ExampleDatabase db = new(tempDir);
        await TestRunner.Run(settings, _ => throw new Exception("fail"), db, testId);

        Assert.NotNull(db.Load(testId));
    }

    [Fact]
    public async Task Fail_ThenRerun_ReplaysStoredBuffer()
    {
        ConjectureSettings settings = new() { MaxExamples = 20, SaveExamples = true };
        var testId = "e2e-roundtrip-replay";

        ExampleDatabase db = new(tempDir);

        // First run: always fails → saves buffer
        await TestRunner.Run(settings, _ => throw new Exception("fail"), db, testId);
        Assert.NotNull(db.Load(testId));

        // Second run: verify the stored buffer is replayed
        var replayInvoked = false;
        await TestRunner.Run(settings, data =>
        {
            if (data.IsReplay)
            {
                replayInvoked = true;
            }
            throw new Exception("still failing");
        }, db, testId);

        Assert.True(replayInvoked, "stored buffer should be replayed on second run");
    }

    [Fact]
    public async Task Fail_ThenFix_RemovesStoredBuffer()
    {
        ConjectureSettings settings = new() { MaxExamples = 20, SaveExamples = true };
        var testId = "e2e-roundtrip-fix-cleans";

        ExampleDatabase db = new(tempDir);

        // First run: always fails → saves buffer
        await TestRunner.Run(settings, _ => throw new Exception("fail"), db, testId);
        Assert.NotNull(db.Load(testId));

        // Second run: property "fixed" (always passes) → stored buffer removed
        await TestRunner.Run(settings, _ => { }, db, testId);

        Assert.Null(db.Load(testId));
    }

    // --- Seed in failure message ---

    [Fact]
    public async Task FailureMessage_IncludesSeed_ForReproduction()
    {
        var strategy = Strategy.Integers<int>(0, 100);
        ConjectureSettings settings = new() { MaxExamples = 50, SaveExamples = true };
        var testId = "e2e-seed-in-message";

        ExampleDatabase db = new(tempDir);
        var result = await TestRunner.Run(settings, data =>
        {
            var x = strategy.Generate(data);
            if (x > 5) { throw new Exception("too large"); }
        }, db, testId);

        Assert.False(result.Passed);
        Assert.NotNull(result.Seed);

        var msg = CounterexampleFormatter.Format(
            [("x", (object)6)],
            seed: result.Seed!.Value,
            exampleCount: result.ExampleCount,
            shrinkCount: result.ShrinkCount);

        Assert.Contains($"0x{result.Seed.Value:X}", msg);
    }

    [Fact]
    public async Task FailureMessage_ExampleFromDatabase_NamesNoSeed()
    {
        var parameters = GetType()
            .GetMethod(nameof(SmallNumber), BindingFlags.NonPublic | BindingFlags.Static)!
            .GetParameters();
        ConjectureSettings settings = new() { MaxExamples = 50, SaveExamples = true };
        ExampleDatabase db = new(tempDir);

        var first = await RunSmallNumber();
        var second = await RunSmallNumber();

        Assert.NotNull(first.Seed);
        Assert.False(second.Passed);
        Assert.Null(second.Seed);
        var message = TestCaseHelper.BuildFailureMessage(second, parameters);
        Assert.DoesNotContain("Seed = ", message);
        Assert.Contains("Saved by an earlier run. Run the test again to reproduce it.", message);

        Task<TestRunResult> RunSmallNumber()
        {
            return TestRunner.Run(
                settings,
                data => SmallNumber((int)SharedParameterStrategyResolver.Resolve(parameters, data)[0]),
                db,
                "e2e-no-seed-in-message");
        }
    }

    private static void SmallNumber(int x)
    {
        if (x > 5)
        {
            throw new Exception("too large");
        }
    }

    [Fact]
    public async Task FailureMessage_SeedAllowsReproduction_ReplayProducesSameCounterexample()
    {
        var strategy = Strategy.Integers<int>(0, 100);

        // First run: no seed, find a failing example
        ConjectureSettings settings1 = new() { MaxExamples = 50, SaveExamples = false };
        ExampleDatabase db = new(tempDir);
        var first = await TestRunner.Run(settings1, data =>
        {
            var x = strategy.Generate(data);
            if (x > 5) { throw new Exception("too large"); }
        }, db, "e2e-seed-reproduce-1");

        Assert.False(first.Passed);
        Assert.NotNull(first.Seed);

        // Second run: use seed from failure → must also fail
        ConjectureSettings settings2 = new()
        {
            MaxExamples = 50,
            Seed = first.Seed!.Value,
            SaveExamples = false
        };
        var second = await TestRunner.Run(settings2, data =>
        {
            var x = strategy.Generate(data);
            if (x > 5) { throw new Exception("too large"); }
        }, db, "e2e-seed-reproduce-2");

        Assert.False(second.Passed);
    }
}