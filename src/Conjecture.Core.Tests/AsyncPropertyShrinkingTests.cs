// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Diagnostics;

using Conjecture;
using Conjecture.Internal;

namespace Conjecture.Core.Tests;

public sealed class AsyncPropertyShrinkingTests : IDisposable
{
    private readonly string tempDir;
    private readonly ExampleDatabase db;

    public AsyncPropertyShrinkingTests()
    {
        tempDir = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
        Directory.CreateDirectory(tempDir);
        db = new(tempDir);
    }

    public void Dispose()
    {
        try { Directory.Delete(tempDir, recursive: true); } catch (IOException) { }
    }

    [Fact]
    public async Task AsyncFailingTest_ShrinksToMinimalCounterexample()
    {
        var result = await TestRunner.RunAsync(
            new ConjectureSettings { MaxExamples = 200, Seed = 1UL },
            async data =>
            {
                var x = Strategy.Integers<int>(0, 100).Generate(data);
                await Task.Yield();
                if (x > 5)
                {
                    throw new InvalidOperationException("too large");
                }
            });

        Assert.False(result.Passed);
        Assert.True(result.ShrinkCount > 0);
        var replay = ConjectureData.ForRecord(result.Counterexample!);
        var shrunkValue = Strategy.Integers<int>(0, 100).Generate(replay);
        Assert.Equal(6, shrunkValue);
    }

    [Fact]
    public async Task AsyncProperty_Deadline_TerminatesLongRunningExample()
    {
        ConjectureSettings settings = new()
        {
            MaxExamples = 100,
            Deadline = TimeSpan.FromMilliseconds(200),
        };

        var sw = Stopwatch.StartNew();
        await Assert.ThrowsAsync<ConjectureException>(async () =>
            await TestRunner.RunAsync(settings, async _ => await Task.Delay(10_000)));
        sw.Stop();

        Assert.True(sw.ElapsedMilliseconds < 5_000,
            $"Per-example deadline should terminate within 5s, took {sw.ElapsedMilliseconds}ms");
    }

    [Fact]
    public async Task ForAll_ExampleOverTheDeadline_ShowsItAndTheSeed()
    {
        ConjectureSettings settings = new() { Deadline = TimeSpan.FromMilliseconds(50), Seed = 0xCAFE };

        var failure = await Assert.ThrowsAsync<ConjectureException>(
            () => Property.ForAll(Strategy.Constant(42), static _ => Task.Delay(10_000), settings));

        Assert.Equal(
            string.Join(
                Environment.NewLine,
                "An example took longer than the deadline of 50 ms.",
                "value = 42",
                "Reproduce with: new ConjectureSettings { Seed = 0xCAFE }"),
            failure.Message);
    }

    [Fact]
    public async Task ForAll_CommandOverTheDeadline_ShowsTheStepsAndTheSeed()
    {
        ConjectureSettings settings = new() { Deadline = TimeSpan.FromMilliseconds(200), Seed = 1 };

        var failure = await Assert.ThrowsAsync<ConjectureException>(() => Property.ForAll<int, string>(new SlowMachine(), settings: settings));

        Assert.Equal(
            string.Join(
                Environment.NewLine,
                "An example took longer than the deadline of 200 ms.",
                "Executed steps:",
                "  [0] \"go\" → state=1",
                "  [1] \"go\"",
                "Reproduce with: new ConjectureSettings { Seed = 0x1 }"),
            failure.Message);
    }

    /// <summary>Hangs in its second command.</summary>
    private sealed class SlowMachine : IStateMachineAsync<int, string>
    {
        public ValueTask<int> InitialState(CancellationToken cancellationToken)
        {
            return ValueTask.FromResult(0);
        }

        public IEnumerable<Strategy<string>> Commands(int state)
        {
            yield return Strategy.Constant("go");
        }

        public async ValueTask<int> RunCommand(int state, string command, CancellationToken cancellationToken)
        {
            if (state > 0)
            {
                await Task.Delay(10_000, cancellationToken);
            }

            return state + 1;
        }

        public ValueTask Invariant(int state, CancellationToken cancellationToken)
        {
            return ValueTask.CompletedTask;
        }
    }

    [Fact]
    public async Task ShrinkingReplays_AreAsyncAware()
    {
        // Real async continuations within shrinking replays must complete correctly
        var result = await TestRunner.RunAsync(
            new ConjectureSettings { MaxExamples = 200, Seed = 7UL },
            async data =>
            {
                var x = Strategy.Integers<int>(0, 500).Generate(data);
                await Task.Delay(0); // forces a real thread-pool continuation
                if (x > 10)
                {
                    throw new InvalidOperationException("too large");
                }
            });

        Assert.False(result.Passed);
        Assert.True(result.ShrinkCount > 0);
        var replay = ConjectureData.ForRecord(result.Counterexample!);
        var shrunkValue = Strategy.Integers<int>(0, 500).Generate(replay);
        Assert.Equal(11, shrunkValue);
    }

    [Fact]
    public async Task RunAsync_WithDatabase_FailingTest_SavesBufferToDatabase()
    {
        var settings = new ConjectureSettings { MaxExamples = 10, SaveExamples = true };
        var testId = "async-fail-save";

        await TestRunner.RunAsync(settings, _ => throw new InvalidOperationException("fail"), db, testId);

        Assert.NotNull(db.Load(testId));
    }

    [Fact]
    public async Task RunAsync_WithDatabase_ReplaysStoredBufferOnSecondRun()
    {
        var settings = new ConjectureSettings { MaxExamples = 10, SaveExamples = true };
        var testId = "async-replay";
        var replayInvoked = false;

        // First run: fails and saves
        await TestRunner.RunAsync(settings, _ => throw new InvalidOperationException("fail"), db, testId);
        Assert.NotNull(db.Load(testId));

        // Second run: replays stored buffer first
        await TestRunner.RunAsync(settings, async data =>
        {
            if (data.IsReplay)
            {
                replayInvoked = true;
            }

            await Task.Yield();
            throw new InvalidOperationException("fail");
        }, db, testId);

        Assert.True(replayInvoked, "stored buffer should be replayed on second run");
    }

    [Fact]
    public async Task RunAsync_WithDatabase_PassingReplay_ClearsDatabase()
    {
        var settings = new ConjectureSettings { MaxExamples = 10, SaveExamples = true };
        var testId = "async-passing-clears";

        db.Save(testId, [IRNode.ForBoolean(false)]);

        await TestRunner.RunAsync(settings, async _ => await Task.Yield(), db, testId);

        Assert.Null(db.Load(testId));
    }
}