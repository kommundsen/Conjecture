// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Reflection;

using Conjecture;
using Conjecture.Internal;

using Xunit;

namespace Conjecture.Core.Tests;

public sealed class PropertyTestAttributeDatabaseTests : IDisposable
{
    private readonly string tempDir;
    private readonly ExampleDatabase db;

    public PropertyTestAttributeDatabaseTests()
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
    public void FailingTest_Database_BufferSavedToDatabase()
    {
        ConjectureSettings settings = new() { MaxExamples = 10, SaveExamples = true };
        var testId = "db-test-failing";

        TestRunner.Run(settings, _ => throw new InvalidOperationException("fail"), db, testId);

        Assert.NotNull(db.Load(testId));
    }

    [Fact]
    public void FailingTest_SecondRun_ReplaysStoredBuffer()
    {
        ConjectureSettings settings = new() { MaxExamples = 10, SaveExamples = true };
        var testId = "db-test-replay";
        var replayInvoked = false;

        // First run: fails and saves buffer
        TestRunner.Run(settings, _ => throw new InvalidOperationException("fail"), db, testId);

        // Second run: stored buffer should be replayed
        TestRunner.Run(settings, data =>
        {
            if (data.IsReplay)
            {
                replayInvoked = true;
            }

            throw new InvalidOperationException("fail");
        }, db, testId);

        Assert.True(replayInvoked, "stored buffer should have been replayed on the second run");
    }

    [Fact]
    public void PassingTest_AfterStoredFailure_ClearsBuffer()
    {
        ConjectureSettings settings = new() { MaxExamples = 10, SaveExamples = true };
        var testId = "db-test-clear";

        // Pre-save a buffer as if a previous failure occurred
        db.Save(testId, [IRNode.ForBoolean(false)]);

        // Run that now passes — stored buffer should be removed
        TestRunner.Run(settings, _ => { }, db, testId);

        Assert.Null(db.Load(testId));
    }
}