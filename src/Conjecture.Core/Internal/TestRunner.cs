// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

// Derived from the Python Hypothesis library.
// Original copyright: Copyright (c) 2013-present, David R. MacIver and contributors.

using System.Diagnostics;
using System.Runtime.ExceptionServices;

using Microsoft.Extensions.Logging;

namespace Conjecture.Internal;

internal static class TestRunner
{
    private readonly record struct DbContext(ExampleDatabase Database, string TestId);

    private readonly record struct ReplayResult(
        Status Status, IReadOnlyDictionary<string, double> Observations, Exception? Failure, bool TimedOut = false);

    private readonly record struct ShrinkResult(
        IReadOnlyList<IRNode> Nodes, int ShrinkCount, Exception Failure, bool Stopped, Explanation? Explanation, Exception? Error);

    internal static Task<TestRunResult> Run(
        ConjectureSettings settings,
        Action<ConjectureData> test,
        ExampleDatabase db,
        string testId)
    {
        return RunCore(settings, WrapSync(test), db, testId, describe: null);
    }

    internal static Task<TestRunResult> Run(ConjectureSettings settings, Action<ConjectureData> test)
    {
        return RunGenerationCore(settings, WrapSync(test), null, describe: null);
    }

    /// <param name="settings">How to run the test.</param>
    /// <param name="test">Runs one example.</param>
    /// <param name="db">Where failing examples are saved.</param>
    /// <param name="testId">What the test is called in <paramref name="db"/>.</param>
    /// <param name="describe">Shows an example that took too long, and how to reproduce it.</param>
    internal static Task<TestRunResult> RunAsync(
        ConjectureSettings settings,
        Func<ConjectureData, Task> test,
        ExampleDatabase db,
        string testId,
        Func<IReadOnlyList<IRNode>, ulong, string>? describe = null)
    {
        return RunCore(settings, test, db, testId, describe);
    }

    internal static Task<TestRunResult> RunAsync(
        ConjectureSettings settings,
        Func<ConjectureData, Task> test,
        Func<IReadOnlyList<IRNode>, ulong, string>? describe = null)
    {
        return RunGenerationCore(settings, test, null, describe);
    }

    private static async Task<TestRunResult> RunCore(
        ConjectureSettings settings,
        Func<ConjectureData, Task> test,
        ExampleDatabase db,
        string testId,
        Func<IReadOnlyList<IRNode>, ulong, string>? describe)
    {
        var useDb = settings.SaveExamples && settings.Seed is null;

        if (useDb)
        {
            var nodes = db.Load(testId);
            if (nodes is not null)
            {
                Instruments.DatabaseReplaysTotal.Add(1);
                var replay = await ReplayAsync(nodes, test, settings.Deadline);
                if (replay.Failure is ConjectureException)
                {
                    ExceptionDispatchInfo.Capture(replay.Failure).Throw();
                }

                if (replay.Failure is not null)
                {
                    Instruments.ExamplesTotal.Add(1);
                    Instruments.FailuresTotal.Add(1);
                    var shrunk = await ShrinkAsync(nodes, replay.Failure, test, settings);
                    db.Save(testId, shrunk.Nodes);
                    Instruments.DatabaseSavesTotal.Add(1);
                    return Fail(shrunk, nodes, seed: null, 1);
                }

                db.Delete(testId);
            }
        }

        DbContext? dbContext = useDb ? new(db, testId) : null;
        return await RunGenerationCore(settings, test, dbContext, describe);
    }

    private static async Task<TestRunResult> RunGenerationCore(
        ConjectureSettings settings,
        Func<ConjectureData, Task> test,
        DbContext? dbContext,
        Func<IReadOnlyList<IRNode>, ulong, string>? describe)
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

        try
        {
            TestRounds rounds = new(settings);
            TestRunResult result;
            do
            {
                result = await RunRound(settings, test, dbContext, describe, rounds);
            }
            while (result.Passed && rounds.TryContinue());

            if (rounds.IsTimed)
            {
                Instruments.DurationSeconds.Record(rounds.Elapsed.TotalSeconds);
            }

            if (result.Passed)
            {
                if (rounds.IsTimed && settings.Logger.IsEnabled(LogLevel.Information))
                {
                    Log.Tested(settings.Logger, rounds.Tally.Describe(rounds.Rejected));
                }

                CheckLabels(rounds.Tally, settings.Logger);
            }

            rootActivity?.SetTag("test.status", result.Passed ? "pass" : "fail");
            return result;
        }
        finally
        {
            rootActivity?.Stop();
        }
    }

    private static async Task<TestRunResult> RunRound(
        ConjectureSettings settings,
        Func<ConjectureData, Task> test,
        DbContext? dbContext,
        Func<IReadOnlyList<IRNode>, ulong, string>? describe,
        TestRounds rounds)
    {
        var logger = rounds.ProgressLogger;
        var seed = rounds.Seed;
        SplittableRandom rng = new(seed);
        var constants = settings.FindConstants();
        var valid = 0;
        var unsatisfied = 0;
        var totalAttempts = 0;
        var unsatisfiedWarnLogged = false;
        var generationSw = Stopwatch.StartNew();
        var generationBudget = settings.UseTargeting
            ? Math.Max(1, (int)(settings.MaxExamples * (1.0 - settings.TargetingProportion)))
            : settings.MaxExamples;
        var maxAttempts = settings.MaxExamples * 200;
        var tally = rounds.Tally;
        var showsTested = settings.Logger.IsEnabled(LogLevel.Information);
        var deadline = settings.Deadline;
        Stopwatch exampleSw = new();
        var lastRejection = "";
        var measuredEnough = false;
        Dictionary<string, (IReadOnlyList<IRNode> Nodes, double Score)> bestPerLabel = [];

        var generationActivity = ConjectureObservability.ActivitySource.StartActivity("PropertyTest.Generation");

        try
        {
            while (totalAttempts < maxAttempts)
            {
                // Stop when we've reached the generation budget AND have observations to target,
                // or when we've exhausted the full MaxExamples budget.
                var atGenerationBudget = valid >= generationBudget && bestPerLabel.Count > 0;
                if ((valid >= settings.MaxExamples || atGenerationBudget || measuredEnough) && (rounds.IsTimed || !tally.NeedsMore()))
                {
                    break;
                }

                if (rounds.IsTimeUp)
                {
                    break;
                }

                totalAttempts++;
                var data = ConjectureData.ForGeneration(rng.Split(), constants, showsTested);
                CurrentExample.Data.Value = data;
                exampleSw.Restart();
                try
                {
                    if (!await FinishesWithin(deadline, test(data)))
                    {
                        throw DeadlineExceeded(deadline!.Value, describe?.Invoke([.. data.IRNodes], seed));
                    }

                    valid++;
                    tally.Add(data);

                    // Without drawn values, each example is the same search again.
                    measuredEnough = data.MeasuresTime && data.IRNodes.Count == 0 && generationSw.Elapsed > settings.MeasuringTimeLimit;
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
                        throw DeadlineExceeded(deadline!.Value, describe?.Invoke([.. data.IRNodes], seed));
                    }
                }
                catch (UnsatisfiedAssumptionException rejection)
                {
                    data.MarkInvalid();
                    lastRejection = rejection.Message;
                    unsatisfied++;
                    rounds.Rejected++;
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
                        ctx.Database.Save(ctx.TestId, shrunk.Nodes);
                        Instruments.DatabaseSavesTotal.Add(1);
                    }

                    generationSw.Stop();
                    RecordDuration();
                    Log.PropertyTestFailure(settings.Logger, valid + 1, $"0x{seed:X16}");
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
            RecordDuration();
            Log.GenerationCompleted(logger, valid, unsatisfied, generationSw.Elapsed.TotalMilliseconds);

            if (tally.ExampleCount == 0 && unsatisfied > 0)
            {
                throw TooManyRejections(unsatisfied, valid, lastRejection);
            }

            if (showsTested && !rounds.IsTimed)
            {
                Log.Tested(logger, tally.Describe(unsatisfied));
            }

            // Targeting phase: the labels take turns, one example each.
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

                    var climbers = labels.ToDictionary(label => label, label =>
                        new HillClimber(bestPerLabel[label].Nodes, bestPerLabel[label].Score, label, EvalForClimb, perturbRng, logger));
                    Queue<IAsyncEnumerator<bool>> turns = new(climbers.Values.Select(static climber => climber.Climb().GetAsyncEnumerator()));
                    while (budgetRemaining > 0 && !rounds.IsTimeUp && failingNodes is null && turns.TryDequeue(out var turn))
                    {
                        if (await turn.MoveNextAsync())
                        {
                            budgetRemaining--;
                            turns.Enqueue(turn);
                        }
                    }

                    var currentScores = climbers.ToDictionary(static pair => pair.Key, static pair => pair.Value.Score);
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
                            ctx.Database.Save(ctx.TestId, shrunk.Nodes);
                            Instruments.DatabaseSavesTotal.Add(1);
                        }

                        Instruments.FailuresTotal.Add(1);
                        Log.PropertyTestFailure(settings.Logger, valid + 1, $"0x{seed:X16}");
                        return Fail(shrunk, failingNodes, seed, valid + 1);
                    }

                    return TestRunResult.Pass(seed, valid, currentScores);

                }
                finally
                {
                    targetingActivity?.Stop();
                }
            }

            return TestRunResult.Pass(seed, valid);

        }
        finally
        {
            generationActivity?.Stop();
        }

        void RecordDuration()
        {
            if (!rounds.IsTimed)
            {
                Instruments.DurationSeconds.Record(generationSw.Elapsed.TotalSeconds);
            }
        }
    }

    /// <summary>Comes last, because a failing example says more than a rare label.</summary>
    private static void CheckLabels(ExampleTally tally, ILogger logger)
    {
        if (tally.DescribeTooRare() is { } tooRare)
        {
            throw new ConjectureException(tooRare);
        }

        if (tally.DescribeUncertain() is { } uncertain)
        {
            Log.LabelUncertain(logger, uncertain);
        }
    }

    private static ConjectureException DeadlineExceeded(TimeSpan deadline, string? example)
    {
        var message = $"An example took longer than the deadline of {deadline.TotalMilliseconds:0} ms.";
        return new(example is null ? message : message + Environment.NewLine + example);
    }

    private static ConjectureException TooManyRejections(int rejected, int tested, string lastReason)
    {
        return new($"{Amount.Of(rejected, "example")} rejected and {tested} tested. Last reason: {lastReason}");
    }

    private static Func<ConjectureData, Task> WrapSync(Action<ConjectureData> test)
    {
        return data => { test(data); return Task.CompletedTask; };
    }

    private static TestRunResult Fail(ShrinkResult shrunk, IReadOnlyList<IRNode> original, ulong? seed, int exampleCount)
    {
        return TestRunResult.Fail(shrunk.Nodes, original, seed, exampleCount, shrunk.ShrinkCount, shrunk.Failure, shrunk.Stopped, shrunk.Explanation, shrunk.Error);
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
        var explanation = finished && settings.ExplainFailures ? await Explain() : null;
        return new(state.Nodes, state.ShrinkCount, smallestFailure, Stopped: !finished, explanation, state.Error);

        async Task<Explanation?> Explain()
        {
            try
            {
                return await FailureExplainer.ExplainAsync(state.Nodes, RunExperiment, settings.ExplainTimeLimit, settings.FindConstants());
            }
            catch (Exception ex)
            {
                // The example is worth more than the remarks about it.
                state.Error ??= ex;
                Log.ExplainingFailed(settings.Logger, ex);
                return null;
            }
        }

        async ValueTask<Effect> RunExperiment(ConjectureData data, TimeSpan timeLeft)
        {
            try
            {
                var replay = await ReplayAsync(data, test, settings.Deadline < timeLeft ? settings.Deadline : timeLeft);
                return replay.TimedOut ? Effect.Unknown
                    : replay.Failure is not null ? await IsSameFailure(replay.Failure) ? Effect.SameFailure : Effect.OtherFailure
                    : replay.Status == Status.Valid ? Effect.Passes
                    : Effect.Unknown;
            }
            catch (TestStoppedException)
            {
                return Effect.Unknown;
            }
        }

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
}