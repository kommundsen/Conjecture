// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

// Derived from the Python Hypothesis library.
// Original copyright: Copyright (c) 2013-present, David R. MacIver and contributors.

using System.Diagnostics;

using Microsoft.Extensions.Logging;

namespace Conjecture.Internal;

internal static class TestRunner
{
    private readonly record struct DbContext(ExampleDatabase Database, string TestIdHash);

    private readonly record struct ReplayResult(
        Status Status, IReadOnlyDictionary<string, double> Observations, Exception? Failure, bool TimedOut = false);

    private readonly record struct ShrinkResult(
        IReadOnlyList<IRNode> Nodes, int ShrinkCount, Exception Failure, bool Stopped);

    internal static Task<TestRunResult> Run(
        ConjectureSettings settings,
        Action<ConjectureData> test,
        ExampleDatabase db,
        string testIdHash)
    {
        return RunCore(settings, WrapSync(test), db, testIdHash);
    }

    internal static Task<TestRunResult> Run(ConjectureSettings settings, Action<ConjectureData> test)
    {
        return RunGenerationCore(settings, WrapSync(test), null);
    }

    internal static Task<TestRunResult> RunAsync(
        ConjectureSettings settings,
        Func<ConjectureData, Task> test,
        ExampleDatabase db,
        string testIdHash)
    {
        return RunCore(settings, test, db, testIdHash);
    }

    internal static Task<TestRunResult> RunAsync(
        ConjectureSettings settings,
        Func<ConjectureData, Task> test)
    {
        return RunGenerationCore(settings, test, null);
    }

    private static async Task<TestRunResult> RunCore(
        ConjectureSettings settings,
        Func<ConjectureData, Task> test,
        ExampleDatabase db,
        string testIdHash)
    {
        var useDb = settings.UseDatabase && settings.Seed is null;

        if (useDb)
        {
            var stored = db.Load(testIdHash);
            foreach (var buffer in stored)
            {
                var nodes = DeserializeNodes(buffer);
                Instruments.DatabaseReplaysTotal.Add(1);
                var replay = await ReplayAsync(nodes, test, settings.Deadline);
                if (replay.Failure is not null)
                {
                    Instruments.ExamplesTotal.Add(1);
                    Instruments.FailuresTotal.Add(1);
                    var shrunk = await ShrinkAsync(nodes, replay.Failure, test, settings);
                    db.Delete(testIdHash);
                    db.Save(testIdHash, SerializeNodes(shrunk.Nodes));
                    Instruments.DatabaseSavesTotal.Add(1);
                    return Fail(shrunk, nodes, seed: null, 1);
                }
            }

            if (stored.Count > 0)
            {
                db.Delete(testIdHash);
            }
        }

        DbContext? dbContext = useDb ? new(db, testIdHash) : null;
        return await RunGenerationCore(settings, test, dbContext);
    }

    private static async Task<TestRunResult> RunGenerationCore(
        ConjectureSettings settings,
        Func<ConjectureData, Task> test,
        DbContext? dbContext)
    {
        var rootActivity = ConjectureObservability.ActivitySource.StartActivity("PropertyTest");
        var seedTag = settings.Seed.HasValue ? $"0x{settings.Seed.Value:X16}" : "random";
        rootActivity?.SetTag("conjecture.seed", seedTag);
        rootActivity?.SetTag("conjecture.max_examples", settings.MaxExamples);
        if (settings.TestName is not null)
        {
            rootActivity?.SetTag("test.name", settings.TestName);
        }

        if (settings.TestClassName is not null)
        {
            rootActivity?.SetTag("test.class.name", settings.TestClassName);
        }

        var logger = settings.Logger;
        var seed = settings.Seed ?? (ulong)Random.Shared.NextInt64();
        SplittableRandom rng = new(seed);
        var valid = 0;
        var unsatisfied = 0;
        var totalAttempts = 0;
        var unsatisfiedWarnLogged = false;
        var generationSw = Stopwatch.StartNew();
        var generationBudget = settings.UseTargeting
            ? Math.Max(1, (int)(settings.MaxExamples * (1.0 - settings.TargetingProportion)))
            : settings.MaxExamples;
        var maxAttempts = settings.MaxExamples * 200;
        var deadline = settings.Deadline;
        Stopwatch exampleSw = new();
        var lastRejection = "";
        Dictionary<string, (IReadOnlyList<IRNode> Nodes, double Score)> bestPerLabel = [];

        var generationActivity = ConjectureObservability.ActivitySource.StartActivity("PropertyTest.Generation");

        try
        {
            while (totalAttempts < maxAttempts)
            {
                // Stop when we've reached the generation budget AND have observations to target,
                // or when we've exhausted the full MaxExamples budget.
                var atGenerationBudget = valid >= generationBudget && bestPerLabel.Count > 0;
                if (valid >= settings.MaxExamples || atGenerationBudget)
                {
                    break;
                }

                totalAttempts++;
                var data = ConjectureData.ForGeneration(rng.Split());
                CurrentExample.Data.Value = data;
                exampleSw.Restart();
                try
                {
                    if (!await FinishesWithin(deadline, test(data)))
                    {
                        throw DeadlineExceeded(deadline!.Value);
                    }

                    valid++;
                    Instruments.ExamplesTotal.Add(1);
                    foreach ((var label, var score) in data.Observations)
                    {
                        if (!bestPerLabel.TryGetValue(label, out var current) || score > current.Score)
                        {
                            bestPerLabel[label] = (data.IRNodes, score);
                        }
                    }

                    if (exampleSw.Elapsed > deadline)
                    {
                        throw DeadlineExceeded(deadline!.Value);
                    }
                }
                catch (UnsatisfiedAssumptionException rejection)
                {
                    data.MarkInvalid();
                    lastRejection = rejection.Message;
                    unsatisfied++;
                    Instruments.RejectionsTotal.Add(1);
                    if (!unsatisfiedWarnLogged && valid > 0 && unsatisfied > valid * settings.MaxUnsatisfiedRatio / 2)
                    {
                        unsatisfiedWarnLogged = true;
                        Log.HighUnsatisfiedRatio(logger, unsatisfied, valid, settings.MaxUnsatisfiedRatio);
                    }

                    if (unsatisfied > (long)Math.Max(valid, 1) * settings.MaxUnsatisfiedRatio)
                    {
                        throw TooManyRejections(unsatisfied, valid, lastRejection);
                    }
                }
                catch (Exception ex) when (ex is ConjectureException or TestStoppedException)
                {
                    throw;
                }
                catch (Exception failureEx)
                {
                    data.MarkInteresting();
                    Instruments.ExamplesTotal.Add(1);
                    Instruments.FailuresTotal.Add(1);
                    var firstFailureNodes = data.IRNodes;
                    generationActivity?.SetTag("examples", valid + 1);
                    generationActivity?.SetTag("failures", 1);
                    generationActivity?.SetTag("rejections", unsatisfied);
                    generationActivity?.Stop();

                    var shrinkActivity = ConjectureObservability.ActivitySource.StartActivity("PropertyTest.Shrinking");
                    var shrunk = await ShrinkAsync(firstFailureNodes, failureEx, test, settings);
                    shrinkActivity?.SetTag("reductions", shrunk.ShrinkCount);
                    shrinkActivity?.Stop();

                    if (dbContext is DbContext ctx)
                    {
                        ctx.Database.Save(ctx.TestIdHash, SerializeNodes(shrunk.Nodes));
                        Instruments.DatabaseSavesTotal.Add(1);
                    }

                    generationSw.Stop();
                    Instruments.DurationSeconds.Record(generationSw.Elapsed.TotalSeconds);
                    Log.PropertyTestFailure(logger, valid + 1, $"0x{seed:X16}");
                    rootActivity?.SetTag("test.status", "fail");
                    rootActivity?.Stop();
                    return Fail(shrunk, firstFailureNodes, seed, valid + 1);
                }
                finally
                {
                    CurrentExample.Data.Value = null;
                    data.Freeze();
                }
            }

            generationActivity?.SetTag("examples", valid);
            generationActivity?.SetTag("failures", 0);
            generationActivity?.SetTag("rejections", unsatisfied);
            generationActivity?.Stop();

            generationSw.Stop();
            Instruments.DurationSeconds.Record(generationSw.Elapsed.TotalSeconds);
            Log.GenerationCompleted(logger, valid, unsatisfied, generationSw.Elapsed.TotalMilliseconds);

            if (valid == 0 && unsatisfied > 0)
            {
                throw TooManyRejections(unsatisfied, valid, lastRejection);
            }

            // Targeting phase: round-robin HillClimber across labels, one step per label per cycle.
            if (settings.UseTargeting && bestPerLabel.Count > 0)
            {
                var targetingActivity = ConjectureObservability.ActivitySource.StartActivity("PropertyTest.Targeting");

                try
                {
                    var budgetRemaining = settings.MaxExamples - generationBudget;
                    SplittableRandom perturbRng = new(rng.NextUInt64());
                    var labels = bestPerLabel.Keys.ToList();
                    var targetingLabels = string.Join(", ", labels);
                    Log.TargetingStarted(logger, targetingLabels);
                    var currentNodes = bestPerLabel.ToDictionary(kvp => kvp.Key, kvp => kvp.Value.Nodes);
                    var currentScores = bestPerLabel.ToDictionary(kvp => kvp.Key, kvp => kvp.Value.Score);
                    IReadOnlyList<IRNode>? failingNodes = null;
                    Exception? failure = null;

                    async Task<(Status, IReadOnlyDictionary<string, double>)> EvalForClimb(IReadOnlyList<IRNode> nodes)
                    {
                        var replay = await ReplayAsync(nodes, test, deadline);
                        if (replay.Failure is not null)
                        {
                            failingNodes = nodes;
                            failure = replay.Failure;
                        }

                        return (replay.Status, replay.Observations);
                    }

                    var labelIdx = 0;
                    while (budgetRemaining > 0 && failingNodes is null)
                    {
                        var label = labels[labelIdx++ % labels.Count];

                        // budget: 2 so the greedy pass can try both value+1 and value-1 per step,
                        // enabling both maximization and minimization (via negated scores) to make
                        // progress with a single label visit.
                        var stepBudget = Math.Min(2, budgetRemaining);
                        (var newNodes, var newScore) = await HillClimber.Climb(
                            currentNodes[label], currentScores[label], label, EvalForClimb, stepBudget, perturbRng, logger);

                        currentNodes[label] = newNodes;
                        currentScores[label] = newScore;
                        budgetRemaining -= stepBudget;
                    }

                    var targetingBestScores = string.Join(", ", currentScores.Select(kvp => $"{kvp.Key}:{kvp.Value}"));
                    Log.TargetingCompleted(logger, targetingLabels, targetingBestScores);
                    foreach (var kvp in currentScores)
                    {
                        Instruments.TargetingBestScore.Record(kvp.Value);
                    }

                    targetingActivity?.SetTag("labels", targetingLabels);
                    var bestScore = currentScores.Count > 0 ? currentScores.Values.Max() : 0.0;
                    targetingActivity?.SetTag("best_score", bestScore);
                    targetingActivity?.Stop();

                    if (failingNodes is not null)
                    {
                        var shrinkActivity = ConjectureObservability.ActivitySource.StartActivity("PropertyTest.Shrinking");
                        var shrunk = await ShrinkAsync(failingNodes, failure!, test, settings);
                        shrinkActivity?.SetTag("reductions", shrunk.ShrinkCount);
                        shrinkActivity?.Stop();

                        if (dbContext is DbContext ctx)
                        {
                            ctx.Database.Save(ctx.TestIdHash, SerializeNodes(shrunk.Nodes));
                            Instruments.DatabaseSavesTotal.Add(1);
                        }

                        Instruments.FailuresTotal.Add(1);
                        Log.PropertyTestFailure(logger, valid + 1, $"0x{seed:X16}");
                        rootActivity?.SetTag("test.status", "fail");
                        rootActivity?.Stop();
                        return Fail(shrunk, failingNodes, seed, valid + 1);
                    }

                    rootActivity?.SetTag("test.status", "pass");
                    rootActivity?.Stop();
                    return TestRunResult.Pass(seed, valid, currentScores);

                }
                finally
                {
                    targetingActivity?.Stop();
                }
            }

            rootActivity?.SetTag("test.status", "pass");
            rootActivity?.Stop();
            return TestRunResult.Pass(seed, valid);

        }
        finally
        {
            generationActivity?.Stop();
            rootActivity?.Stop();
        }
    }

    private static ConjectureException DeadlineExceeded(TimeSpan deadline)
    {
        return new($"An example took longer than the deadline of {deadline.TotalMilliseconds:0} ms.");
    }

    private static ConjectureException TooManyRejections(int rejected, int tested, string lastReason)
    {
        return new($"{rejected} examples were rejected and {tested} were tested. Last reason: {lastReason}");
    }

    private static Func<ConjectureData, Task> WrapSync(Action<ConjectureData> test)
    {
        return data => { test(data); return Task.CompletedTask; };
    }

    private static TestRunResult Fail(ShrinkResult shrunk, IReadOnlyList<IRNode> original, ulong? seed, int exampleCount)
    {
        return TestRunResult.Fail(shrunk.Nodes, original, seed, exampleCount, shrunk.ShrinkCount, shrunk.Failure, shrunk.Stopped);
    }

    /// <summary>Waits for <paramref name="example"/>, and returns <see langword="false"/> if it takes longer than <paramref name="limit"/>.</summary>
    private static async Task<bool> FinishesWithin(TimeSpan? limit, Task example)
    {
        if (limit is { } time && !example.IsCompleted)
        {
            using CancellationTokenSource stopTimer = new();
            if (await Task.WhenAny(example, Task.Delay(time, stopTimer.Token)) != example)
            {
                return false;
            }

            await stopTimer.CancelAsync();
        }

        await example;
        return true;
    }

    /// <summary>Looks for the smallest example that fails in the same way as <paramref name="failure"/>.</summary>
    private static async Task<ShrinkResult> ShrinkAsync(
        IReadOnlyList<IRNode> nodes,
        Exception failure,
        Func<ConjectureData, Task> test,
        ConjectureSettings settings)
    {
        var smallestNodes = nodes;
        var smallestFailure = failure;
        var origin = FailureOrigin.Of(failure);
        var started = Stopwatch.GetTimestamp();

        ShrinkState state = new(nodes, TryExample, settings.ShrinkTimeLimit);
        var finished = await Shrinker.ShrinkAsync(state, settings.Logger);
        return new(state.Nodes, state.ShrinkCount, smallestFailure, Stopped: !finished);

        async ValueTask<ShrinkAttempt> TryExample(IReadOnlyList<IRNode> candidate)
        {
            try
            {
                return await FailsInTheSameWay(candidate);
            }
            catch (TestStoppedException)
            {
                // The test asked to be skipped, but it already failed.
                return new(Status.Valid, candidate, []);
            }
        }

        async ValueTask<ShrinkAttempt> FailsInTheSameWay(IReadOnlyList<IRNode> candidate)
        {
            var limit = TimeForExample();
            var data = ConjectureData.ForShrinking(candidate);
            var replay = await ReplayAsync(data, test, limit);
            if (replay.TimedOut && limit != settings.Deadline)
            {
                throw new ShrinkTimeLimitException();
            }

            if (replay.Failure is null)
            {
                return new(replay.Status, candidate, []);
            }

            // The test may have used other values than the candidate has, so it can be larger than what we have.
            var used = data.IRNodes;
            var isFirst = ReferenceEquals(candidate, nodes);
            if ((!isFirst && !ShrinkHelper.IsSimpler(used, smallestNodes)) || !await IsSameFailure(replay.Failure))
            {
                return new(Status.Valid, candidate, []);
            }

            smallestNodes = used;
            smallestFailure = replay.Failure;
            return new(Status.Interesting, used, data.Collections);
        }

        async ValueTask<bool> IsSameFailure(Exception candidateFailure)
        {
            var candidateOrigin = FailureOrigin.Of(candidateFailure);
            if (candidateOrigin == origin)
            {
                return true;
            }

            if (candidateFailure.GetType() != smallestFailure.GetType())
            {
                return false;
            }

            // The runtime optimizes code while it runs, which can move the place that a stack trace shows.
            // So see where the smallest example fails now.
            var again = await ReplayAsync(smallestNodes, test, TimeForExample());
            if (again.Failure is not null)
            {
                origin = FailureOrigin.Of(again.Failure);
            }

            return candidateOrigin == origin;
        }

        TimeSpan TimeForExample()
        {
            var left = settings.ShrinkTimeLimit - Stopwatch.GetElapsedTime(started);
            var limit = settings.Deadline < left ? settings.Deadline.Value : left;
            return limit > TimeSpan.Zero ? limit : TimeSpan.Zero;
        }
    }

    /// <summary>Runs the test on a recorded example. An example that takes longer than <paramref name="limit"/> doesn't count as a failure.</summary>
    private static Task<ReplayResult> ReplayAsync(IReadOnlyList<IRNode> nodes, Func<ConjectureData, Task> test, TimeSpan? limit)
    {
        return ReplayAsync(ConjectureData.ForRecord(nodes), test, limit);
    }

    private static async Task<ReplayResult> ReplayAsync(ConjectureData data, Func<ConjectureData, Task> test, TimeSpan? limit)
    {
        CurrentExample.Data.Value = data;
        try
        {
            var finished = await FinishesWithin(limit, test(data));
            return new(Status.Valid, data.Observations, null, TimedOut: !finished);
        }
        catch (UnsatisfiedAssumptionException)
        {
            return new(Status.Invalid, data.Observations, null);
        }
        catch (Exception) when (data.Status == Status.Overrun)
        {
            return new(Status.Overrun, data.Observations, null);
        }
        catch (Exception ex) when (ex is not TestStoppedException)
        {
            return new(Status.Interesting, data.Observations, ex);
        }
        finally
        {
            CurrentExample.Data.Value = null;
            data.Freeze();
        }
    }

    private static byte[] SerializeNodes(IReadOnlyList<IRNode> nodes)
    {
        // 4 (count) + per node: 1 (kind) + 8 (value) + 8 (min) + 8 (max) = 25 bytes; Bytes nodes add 4 + rawLen
        var estimatedSize = 4 + nodes.Count * 25;
        using MemoryStream ms = new(estimatedSize);
        using BinaryWriter writer = new(ms);
        writer.Write(nodes.Count);
        foreach (var node in nodes)
        {
            writer.Write((byte)node.Kind);
            writer.Write(node.Value);
            writer.Write(node.Min);
            writer.Write(node.Max);
            if (node.Kind == IRNodeKind.Bytes)
            {
                var raw = node.RawBytes ?? new byte[(int)node.Value];
                writer.Write(raw.Length);
                writer.Write(raw);
            }
        }
        return ms.ToArray();
    }

    private static List<IRNode> DeserializeNodes(byte[] buffer)
    {
        try
        {
            using MemoryStream ms = new(buffer);
            using BinaryReader reader = new(ms);
            var count = reader.ReadInt32();
            List<IRNode> nodes = new(count);
            for (var i = 0; i < count; i++)
            {
                var kind = (IRNodeKind)reader.ReadByte();
                var value = reader.ReadUInt64();
                var min = reader.ReadUInt64();
                var max = reader.ReadUInt64();
                byte[]? rawBytes = null;
                var rawLen = 0;
                if (kind == IRNodeKind.Bytes)
                {
                    rawLen = reader.ReadInt32();
                    rawBytes = reader.ReadBytes(rawLen);
                }

                nodes.Add(kind switch
                {
                    IRNodeKind.Bytes => IRNode.ForBytes(rawLen, rawBytes),
                    IRNodeKind.Boolean => IRNode.ForBoolean(value == 1UL),
                    IRNodeKind.Float64 => IRNode.ForFloat64(value, min, max),
                    IRNodeKind.Float32 => IRNode.ForFloat32(value, min, max),
                    IRNodeKind.StringLength => IRNode.ForStringLength(value, min, max),
                    IRNodeKind.StringChar => IRNode.ForStringChar(value, min, max),
                    _ => IRNode.ForInteger(value, min, max),
                });
            }
            return nodes;
        }
        catch (Exception)
        {
            // Corrupt or unrecognised buffer — treat as no stored example
            return [];
        }
    }
}