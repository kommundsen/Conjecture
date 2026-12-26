// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using Conjecture;
using Conjecture.Internal;

namespace Conjecture.Core.Tests.Internal;

public sealed class TestRunnerDatabaseTests : IDisposable
{
    private readonly string tempDir;
    private readonly string dbPath;
    private readonly ExampleDatabase db;

    public TestRunnerDatabaseTests()
    {
        tempDir = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
        Directory.CreateDirectory(tempDir);
        dbPath = Path.Combine(tempDir, ".conjecture", "examples", "conjecture.db");
        db = new(dbPath);
    }

    public void Dispose()
    {
        db.Dispose();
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
        ConjectureSettings settings = new() { MaxExamples = 10, UseDatabase = true };
        var testId = "test-failing-saves";

        await TestRunner.Run(settings, _ => throw new InvalidOperationException("fail"), db, testId);

        var saved = db.Load(testId);
        Assert.NotEmpty(saved);
    }

    [Fact]
    public async Task Run_FailingThenSameId_ReplaysStoredBufferFirst()
    {
        ConjectureSettings settings = new() { MaxExamples = 10, UseDatabase = true };
        var testId = "test-replay-first";
        var replayInvoked = false;

        // First run: fails and saves
        await TestRunner.Run(settings, _ => throw new InvalidOperationException("fail"), db, testId);
        Assert.NotEmpty(db.Load(testId));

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
        ConjectureSettings settings = new() { MaxExamples = 10, UseDatabase = true };
        var testId = "test-passing-removes";

        // Save a buffer that would be replayed
        db.Save(testId, [0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00]);

        // Run that passes — stored buffer should be removed
        await TestRunner.Run(settings, _ => { }, db, testId);

        Assert.Empty(db.Load(testId));
    }

    [Fact]
    public async Task Run_DatabaseFalse_DoesNotSaveOnFailure()
    {
        ConjectureSettings settings = new() { MaxExamples = 10, UseDatabase = false };
        var testId = "test-no-db-save";

        await TestRunner.Run(settings, _ => throw new InvalidOperationException("fail"), db, testId);

        Assert.Empty(db.Load(testId));
    }

    [Fact]
    public async Task Run_DatabaseFalse_DoesNotReplayStoredBuffer()
    {
        var testId = "test-no-db-replay";

        // Save a buffer manually
        db.Save(testId, [0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00]);

        var replayInvoked = false;
        ConjectureSettings noDbSettings = new() { MaxExamples = 10, UseDatabase = false };
        await TestRunner.Run(noDbSettings, data =>
        {
            if (data.IsReplay)
            {
                replayInvoked = true;
            }
        }, db, testId);

        Assert.False(replayInvoked, "UseDatabase=false should skip DB load");
    }

    [Fact]
    public async Task Run_ExplicitSeed_DoesNotSaveOnFailure()
    {
        ConjectureSettings settings = new() { MaxExamples = 10, Seed = 42UL, UseDatabase = true };
        var testId = "test-seed-no-save";

        await TestRunner.Run(settings, _ => throw new InvalidOperationException("fail"), db, testId);

        Assert.Empty(db.Load(testId));
    }

    [Fact]
    public async Task Run_ExplicitSeed_DoesNotReplayStoredBuffer()
    {
        var testId = "test-seed-no-replay";

        // Save a buffer manually
        db.Save(testId, [0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00]);

        var replayInvoked = false;
        ConjectureSettings settings = new() { MaxExamples = 10, Seed = 99UL, UseDatabase = true };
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