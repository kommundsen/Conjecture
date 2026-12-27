// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using Conjecture;
using Conjecture.Internal;

namespace Conjecture.Core.Tests.Internal;

public sealed class TestRunnerDatabaseTests : IDisposable
{
    private readonly string tempDir;
    private readonly ExampleDatabase db;

    public TestRunnerDatabaseTests()
    {
        tempDir = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
        Directory.CreateDirectory(tempDir);
        db = new(tempDir);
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

    [Fact]
    public async Task Run_FailingTest_Database_SavesBufferToDatabase()
    {
        ConjectureSettings settings = new() { MaxExamples = 10, SaveExamples = true };
        var testId = "test-failing-saves";

        await TestRunner.Run(settings, _ => throw new InvalidOperationException("fail"), db, testId);

        Assert.NotNull(db.Load(testId));
    }

    [Fact]
    public async Task Run_FailingThenSameId_ReplaysStoredBufferFirst()
    {
        ConjectureSettings settings = new() { MaxExamples = 10, SaveExamples = true };
        var testId = "test-replay-first";
        var replayInvoked = false;

        // First run: fails and saves
        await TestRunner.Run(settings, _ => throw new InvalidOperationException("fail"), db, testId);
        Assert.NotNull(db.Load(testId));

        // Second run: replay buffer is attempted first
        await TestRunner.Run(settings, data =>
        {
            if (data.IsReplay)
            {
                replayInvoked = true;
            }
            throw new InvalidOperationException("fail");
        }, db, testId);

        Assert.True(replayInvoked, "stored buffer should have been replayed on second run");
    }

    [Fact]
    public async Task Run_PassingReplay_RemovesBufferFromDatabase()
    {
        ConjectureSettings settings = new() { MaxExamples = 10, SaveExamples = true };
        var testId = "test-passing-removes";

        // Save a buffer that would be replayed
        db.Save(testId, [IRNode.ForBoolean(false)]);

        // Run that passes — stored buffer should be removed
        await TestRunner.Run(settings, _ => { }, db, testId);

        Assert.Null(db.Load(testId));
    }

    [Fact]
    public async Task Run_DatabaseFalse_DoesNotSaveOnFailure()
    {
        ConjectureSettings settings = new() { MaxExamples = 10, SaveExamples = false };
        var testId = "test-no-db-save";

        await TestRunner.Run(settings, _ => throw new InvalidOperationException("fail"), db, testId);

        Assert.Null(db.Load(testId));
    }

    [Fact]
    public async Task Run_DatabaseFalse_DoesNotReplayStoredBuffer()
    {
        var testId = "test-no-db-replay";

        // Save a buffer manually
        db.Save(testId, [IRNode.ForBoolean(false)]);

        var replayInvoked = false;
        ConjectureSettings noDbSettings = new() { MaxExamples = 10, SaveExamples = false };
        await TestRunner.Run(noDbSettings, data =>
        {
            if (data.IsReplay)
            {
                replayInvoked = true;
            }
        }, db, testId);

        Assert.False(replayInvoked, "SaveExamples=false should skip DB load");
    }

    [Fact]
    public async Task Run_ExplicitSeed_DoesNotSaveOnFailure()
    {
        ConjectureSettings settings = new() { MaxExamples = 10, Seed = 42UL, SaveExamples = true };
        var testId = "test-seed-no-save";

        await TestRunner.Run(settings, _ => throw new InvalidOperationException("fail"), db, testId);

        Assert.Null(db.Load(testId));
    }

    [Fact]
    public async Task Run_ExplicitSeed_DoesNotReplayStoredBuffer()
    {
        var testId = "test-seed-no-replay";

        // Save a buffer manually
        db.Save(testId, [IRNode.ForBoolean(false)]);

        var replayInvoked = false;
        ConjectureSettings settings = new() { MaxExamples = 10, Seed = 99UL, SaveExamples = true };
        await TestRunner.Run(settings, data =>
        {
            if (data.IsReplay)
            {
                replayInvoked = true;
            }
        }, db, testId);

        Assert.False(replayInvoked, "explicit Seed should skip DB replay");
    }

    [Fact]
    public async Task Run_SavedExampleOfTargetedPropertyThatIsFixed_Passes()
    {
        ConjectureSettings settings = new() { MaxExamples = 50 };
        var limit = 10;
        var testId = "test-targeted-fixed";

        void Test(ConjectureData data)
        {
            var value = data.NextInteger(0UL, 1000UL);
            Property.Maximize(value);
            Assert.True(value < (ulong)limit);
        }

        var failed = await TestRunner.Run(settings, Test, db, testId);
        limit = 2000;
        var passed = await TestRunner.Run(settings, Test, db, testId);

        Assert.False(failed.Passed);
        Assert.Equal(10UL, failed.Counterexample![0].Value);
        Assert.True(passed.Passed);
    }
}