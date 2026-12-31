// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

// Derived from the Python Hypothesis library.
// Original copyright: Copyright (c) 2013-present, David R. MacIver and contributors.

using System.Diagnostics;
using System.Globalization;
using System.Reflection;
using System.Runtime.ExceptionServices;

using Microsoft.Extensions.Logging;

namespace Conjecture.Internal;

internal static class TestRunner
{
    /// <summary>.NET can wait for 24 days at most. An example gets up to twice its deadline.</summary>
    private static readonly TimeSpan LongestDeadline = TimeSpan.FromDays(10);

    private readonly record struct DbContext(ExampleDatabase Database, string TestId);

    private readonly record struct ReplayResult(
        Status Status, IReadOnlyDictionary<string, double> Observations, Exception? Failure, bool TimedOut = false);

    private readonly record struct ShrinkResult(
        IReadOnlyList<IRNode> Nodes, int ShrinkCount, Exception Failure, string? WhyStopped, Explanation? Explanation, Exception? Error);

    internal static Task<TestRunResult> Run(
        ConjectureSettings settings,
        Action<ConjectureData> test,
        ExampleDatabase db,
        string testId)
    {
        return RunCore(settings, WrapSync(test), new(db, testId), describe: null);
    }

    internal static Task<TestRunResult> Run(ConjectureSettings settings, Action<ConjectureData> test)
    {
        return RunCore(settings, WrapSync(test), null, describe: null);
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
        Func<IReadOnlyList<IRNode>, ulong?, string>? describe = null)
    {
        return RunCore(settings, test, new(db, testId), describe);
    }

    internal static Task<TestRunResult> RunAsync(
        ConjectureSettings settings,
        Func<ConjectureData, Task> test,
        Func<IReadOnlyList<IRNode>, ulong?, string>? describe = null)
    {
        return RunCore(settings, test, null, describe);
    }

    private static async Task<TestRunResult> RunCore(
        ConjectureSettings settings,
        Func<ConjectureData, Task> run,
        DbContext? database,
        Func<IReadOnlyList<IRNode>, ulong?, string>? describe)
    {
        settings = settings.Deadline > LongestDeadline ? settings with { Deadline = LongestDeadline } : settings;
        TimeBudget budget = new(settings.TimeLimit, CurrentExample.Data.Value?.Budget);
        using ExampleWatch watch = new(settings, run, budget);
        Func<ConjectureData, Task> test = watch.Run;
        var dbContext = settings.SaveExamples && settings.Seed is null ? database : null;
        var unfinished = await watch.RunUnfinished(describe);
        var saved = dbContext is { } context ? context.Database.Load(context.TestId) ?? [] : [];
        if (unfinished.Count > 0 || saved.Count > 0)
        {
            var failures = CollectFailures(test, settings);
            List<IReadOnlyList<IRNode>> notTried = [];
            foreach (var nodes in unfinished.Concat(saved))
            {
                if (failures.Count > 0 && (!settings.ReportMultipleBugs || budget.IsUsedUp))
                {
                    notTried.Add(nodes);
                    continue;
                }

                Instruments.DatabaseReplaysTotal.Add(1);
                var replay = await ReplayAsync(nodes, test, settings.Deadline);
                if (replay.Failure is ConjectureException)
                {
                    ExceptionDispatchInfo.Capture(replay.Failure).Throw();
                }

                if (replay.Failure is not null)
                {
                    Instruments.ExamplesTotal.Add(1);
                    await failures.Add(new(nodes, replay.Failure, ExampleCount: 1));
                }
            }

            if (failures.Count > 0)
            {
                Instruments.FailuresTotal.Add(1);
                return await ReportAsync(failures, test, settings, budget, seed: null, dbContext, notTried);
            }

            if (saved.Count > 0)
            {
                dbContext!.Value.Database.Delete(dbContext.Value.TestId);
            }
        }

        return await RunGenerationCore(settings, budget, test, dbContext, describe);
    }

    private static async Task<TestRunResult> RunGenerationCore(
        ConjectureSettings settings,
        TimeBudget budget,
        Func<ConjectureData, Task> test,
        DbContext? dbContext,
        Func<IReadOnlyList<IRNode>, ulong?, string>? describe)
    {
        var rootActivity = ConjectureObservability.ActivitySource.StartActivity("PropertyTest");
        var seedTag = settings.Seed.HasValue ? $"0x{settings.Seed.Value:X}" : "random";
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
            TestRounds rounds = new(settings, budget);
            TestRunResult result;
            do
            {
                result = await RunRound(settings, budget, test, dbContext, describe, rounds);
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

                if (rounds.IsCutShort)
                {
                    var cutShort = DescribeCutShort(settings, rounds.PassedCount);
                    Log.TimeLimitReached(settings.Logger, cutShort);
                    if (settings.Logger is TestOutputLogger)
                    {
                        // Most test runners hide the output of a test that passes.
                        TestOutput.FindWarning()?.Invoke(settings.Test is { } member ? $"{ExampleWatch.NameOf(member)}: {cutShort}" : cutShort);
                    }
                }

                CheckTally(rounds.Tally, settings.Logger);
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
        TimeBudget budget,
        Func<ConjectureData, Task> test,
        DbContext? dbContext,
        Func<IReadOnlyList<IRNode>, ulong?, string>? describe,
        TestRounds rounds)
    {
        var logger = rounds.ProgressLogger;
        var seed = rounds.Seed;
        SplittableRandom rng = new(seed);
        var constants = settings.FindConstants();
        var valid = 0L;
        var unsatisfied = 0L;
        var totalAttempts = 0L;
        var unsatisfiedWarnLogged = false;
        var generationSw = Stopwatch.StartNew();
        var generationBudget = settings.UseTargeting
            ? Math.Max(1, (int)(settings.MaxExamples * (1.0 - settings.TargetingProportion)))
            : settings.MaxExamples;
        var maxAttempts = settings.MaxExamples * 200L;
        var tally = rounds.Tally;
        var earlier = rounds.PassedCount;
        var showsTested = settings.Logger.IsEnabled(LogLevel.Information);
        var deadline = settings.Deadline;
        Stopwatch exampleSw = new();
        var lastRejection = "";
        var measuredEnough = false;
        Dictionary<string, (IReadOnlyList<IRNode> Nodes, double Score)> bestPerLabel = [];
        var failures = CollectFailures(test, settings);
        var otherBugsUntil = TimeSpan.Zero;

        var generationActivity = ConjectureObservability.ActivitySource.StartActivity("PropertyTest.Generation");

        try
        {
            while (totalAttempts < maxAttempts)
            {
                // Stop when we've reached the generation budget AND have observations to target,
                // or when we've exhausted the full MaxExamples budget.
                var atGenerationBudget = valid >= generationBudget && bestPerLabel.Count > 0;
                if ((valid >= settings.MaxExamples || atGenerationBudget || measuredEnough) && (rounds.IsTimed || failures.Count > 0 || !tally.NeedsMore()))
                {
                    break;
                }

                TimeSpan? timeLeft = failures.Count > 0 ? otherBugsUntil - generationSw.Elapsed : null;
                if (rounds.IsTimeUp || failures.IsFull || timeLeft <= TimeSpan.Zero)
                {
                    break;
                }

                // A property inside another one goes on until it has tested something, because the other one can't tell that it didn't.
                if ((budget.IsInside ? tally.ExampleCount : totalAttempts) > 0 && rounds.StopsForLimit())
                {
                    break;
                }

                totalAttempts++;
                var data = ConjectureData.ForGeneration(rng.Split(), constants, showsTested);
                data.Seed = seed;
                CurrentExample.Data.Value = data;
                var extraTime = failures.Count == 0 && deadline is { } allowed ? settings.ExtraTimeFor(allowed, isFirst: tally.ExampleCount == 0, budget.Left) : TimeSpan.Zero;
                data.ExtraTime = extraTime;
                exampleSw.Restart();
                try
                {
                    if (!await FinishesWithin(timeLeft < deadline || deadline is null ? timeLeft : deadline + extraTime, test(data)))
                    {
                        if (failures.Count > 0)
                        {
                            break;
                        }

                        throw StillRuns(data, deadline!.Value, extraTime);
                    }

                    if (exampleSw.Elapsed > deadline)
                    {
                        await TryAgain(data, exampleSw.Elapsed);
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
                }
                catch (Exception rejection) when (rejection is UnsatisfiedAssumptionException || data.FindKnownBug(rejection) is not null)
                {
                    data.MarkInvalid();
                    var knownBug = data.FindKnownBug(rejection);
                    lastRejection = knownBug is null ? rejection.Message : $"It failed with the known bug \"{knownBug}\".";
                    if (knownBug is not null)
                    {
                        tally.AddKnownBugs(data, knownBug);
                    }

                    unsatisfied++;
                    rounds.Rejected++;
                    Instruments.RejectionsTotal.Add(1);
                    if (!unsatisfiedWarnLogged && valid > 0 && unsatisfied > valid * settings.MaxUnsatisfiedRatio / 2)
                    {
                        unsatisfiedWarnLogged = true;
                        Log.HighUnsatisfiedRatio(logger, unsatisfied, valid, settings.MaxUnsatisfiedRatio);
                    }

                    if (unsatisfied > Math.Max(valid, 1) * settings.MaxUnsatisfiedRatio)
                    {
                        if (failures.Count > 0)
                        {
                            break;
                        }

                        throw TooManyRejections(unsatisfied, valid, lastRejection);
                    }
                }
                catch (Exception ex) when (ex is ConjectureException or TestStoppedException)
                {
                    if (failures.Count > 0)
                    {
                        // The failure that was found says more.
                        break;
                    }

                    throw;
                }
                catch (Exception failure)
                {
                    data.MarkInteresting();
                    Instruments.ExamplesTotal.Add(1);
                    valid++;
                    if (failures.Count == 0)
                    {
                        // A small example says more than another bug, so shrinking gets at least half of the time that is left.
                        otherBugsUntil = generationSw.Elapsed + (budget.Left / 2 is { } half && half < settings.OtherBugsTimeLimit ? half : settings.OtherBugsTimeLimit);
                    }

                    await failures.Add(new(data.IRNodes, failure, earlier + valid));

                    // Without drawn values, each example is the same. One that measures the time takes seconds.
                    if (!settings.ReportMultipleBugs || data.IRNodes.Count == 0 || data.MeasuresTime)
                    {
                        break;
                    }
                }
                finally
                {
                    CurrentExample.Data.Value = null;
                    data.Freeze();
                }
            }

            generationActivity?.SetTag("examples", valid);
            generationActivity?.SetTag("failures", failures.Count);
            generationActivity?.SetTag("rejections", unsatisfied);
            generationActivity?.Stop();

            if (failures.Count > 0)
            {
                var failed = await ReportFailuresAsync();
                generationSw.Stop();
                RecordDuration();
                return failed;
            }

            generationSw.Stop();
            RecordDuration();
            Log.GenerationCompleted(logger, valid, unsatisfied, generationSw.Elapsed.TotalMilliseconds);

            if (tally.ExampleCount == 0)
            {
                throw TooManyRejections(unsatisfied, valid, lastRejection, rounds.IsCutShort ? settings.TimeLimit : null);
            }

            if (showsTested && !rounds.IsTimed)
            {
                Log.Tested(logger, measuredEnough && valid < settings.MaxExamples
                    ? $"{tally.Describe(unsatisfied)}{Environment.NewLine}Stopped before {settings.MaxExamples}, because each one repeats the whole search of Property.ForAllSizes. One is usually enough: use [Fact], [Test] or [TestMethod] instead of [PropertyTest]."
                    : tally.Describe(unsatisfied));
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
                    while (budgetRemaining > 0 && !rounds.IsTimeUp && failingNodes is null && turns.Count > 0 && !rounds.StopsForLimit())
                    {
                        var turn = turns.Dequeue();
                        if (await turn.MoveNextAsync())
                        {
                            budgetRemaining--;
                            rounds.Targeted++;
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
                        // The one that failed is counted already.
                        await failures.Add(new(failingNodes, failure!, rounds.PassedCount));
                        return await ReportFailuresAsync();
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

        ConjectureException StillRuns(ConjectureData running, TimeSpan limit, TimeSpan extraTime)
        {
            var howLong = $"It still ran after {Milliseconds(limit + extraTime)}";
            if (!running.IsMakingArgument)
            {
                return DeadlineExceeded(limit, $"{howLong}.{DescribeSlowStrategy(running, limit + extraTime)}", describe?.Invoke([.. running.IRNodes], seed));
            }

            // Making the value again for the message could hang too.
            var hasAttribute = settings.Test?.GetCustomAttributes().Any(static attribute => attribute is IPropertyTest) == true;
            return running.Commands is { Count: > 0 } commands
                ? DeadlineExceeded(limit, $"{howLong}.", CounterexampleFormatter.FormatCommands(commands, seed, hasAttribute))
                : DeadlineExceeded(
                    limit,
                    $"{howLong}, while a strategy was still making the input. The test itself didn't start.",
                    CounterexampleFormatter.FormatExample([], seed, hasAttribute));
        }

        // A busy machine can hold up any example, so only one that is slow twice fails the test.
        async Task TryAgain(ConjectureData slow, TimeSpan first)
        {
            var started = Stopwatch.GetTimestamp();
            var replay = await ReplayAsync([.. slow.IRNodes], test, deadline);
            var second = Stopwatch.GetElapsedTime(started);
            if (replay.Failure is not null)
            {
                ExceptionDispatchInfo.Capture(replay.Failure).Throw();
            }

            if (replay.TimedOut || second > deadline)
            {
                throw DeadlineExceeded(
                    deadline!.Value,
                    $"It took {Milliseconds(first)}, and {(replay.TimedOut ? "too long again" : Milliseconds(second))} when it was tried again.{DescribeSlowStrategy(slow, first, deadline)}",
                    describe?.Invoke([.. slow.IRNodes], seed));
            }

            if (tally.ExampleCount == 0)
            {
                // Nearly every first example is slower, because .NET compiles the code for it.
                return;
            }

            Log.SlowExample(
                settings.Logger,
                $"An example took {Milliseconds(first)}, longer than the deadline of {Milliseconds(deadline!.Value)}, but only {Milliseconds(second)} when it was tried again. The machine was probably busy.");
        }

        void RecordDuration()
        {
            if (!rounds.IsTimed)
            {
                Instruments.DurationSeconds.Record(generationSw.Elapsed.TotalSeconds);
            }
        }

        async Task<TestRunResult> ReportFailuresAsync()
        {
            Instruments.FailuresTotal.Add(1);
            var result = await ReportAsync(failures, test, settings, budget, seed, dbContext, notTried: []);
            Log.PropertyTestFailure(settings.Logger, result.ExampleCount, $"0x{seed:X}");
            return result;
        }
    }

    private static DifferentFailures CollectFailures(Func<ConjectureData, Task> test, ConjectureSettings settings)
    {
        return new(async nodes =>
        {
            try
            {
                return (await ReplayAsync(nodes, test, settings.Deadline ?? settings.OtherBugsTimeLimit)).Failure;
            }
            catch (TestStoppedException)
            {
                return null;
            }
        });
    }

    /// <summary>Shrinks each failure and saves the smallest examples. Shrinking one can find another.</summary>
    /// <param name="failures">What was found.</param>
    /// <param name="test">Runs one example.</param>
    /// <param name="settings">How to run the test.</param>
    /// <param name="budget">How much time is left.</param>
    /// <param name="seed">What the examples came from, or <see langword="null"/> if they were saved.</param>
    /// <param name="dbContext">Where to save the examples, if anywhere.</param>
    /// <param name="notTried">Examples that were saved before and that still have to be.</param>
    private static async Task<TestRunResult> ReportAsync(
        DifferentFailures failures,
        Func<ConjectureData, Task> test,
        ConjectureSettings settings,
        TimeBudget budget,
        ulong? seed,
        DbContext? dbContext,
        IEnumerable<IReadOnlyList<IRNode>> notTried)
    {
        var started = Stopwatch.GetTimestamp();
        List<TestRunResult> results = [];
        for (var i = 0; i < failures.Count; i++)
        {
            var found = failures[i];

            // They share the time, so that several bugs don't take longer than one.
            var longest = settings.ShrinkTimeLimit - Stopwatch.GetElapsedTime(started);
            var left = budget.AtMost(longest);
            var whyStopped = left < longest
                ? $"Shrinking was stopped because the {NameLimit(settings)} was up."
                : $"Shrinking was stopped because it may take {Seconds(settings.ShrinkTimeLimit)} at most.";
            var share = settings with
            {
                ShrinkTimeLimit = left > TimeSpan.Zero ? left / (failures.Count - i) : TimeSpan.Zero,
                ExplainTimeLimit = settings.ExplainTimeLimit / failures.Count,
            };

            using var activity = seed is null ? null : ConjectureObservability.ActivitySource.StartActivity("PropertyTest.Shrinking");
            var shrunk = await ShrinkAsync(found.Nodes, found.Failure, test, share, budget, whyStopped, (nodes, failure) => failures.Add(new(nodes, failure, found.ExampleCount)));
            activity?.SetTag("reductions", shrunk.ShrinkCount);
            results.Add(Fail(shrunk, found.Nodes, seed, found.ExampleCount));
        }

        if (dbContext is { } context)
        {
            context.Database.SaveAll(context.TestId, [.. results.Select(static result => result.Counterexample!), .. notTried]);
            Instruments.DatabaseSavesTotal.Add(1);
        }

        return TestRunResult.WithOtherFailures(results[0], results.Skip(1));
    }

    /// <summary>Comes last, because a failing example says more than a rare label.</summary>
    private static void CheckTally(ExampleTally tally, ILogger logger)
    {
        if (tally.HadFaults is false)
        {
            throw new ConjectureException(FaultRunner.NothingTested);
        }

        if (tally.DescribeTooRare() is { } tooRare)
        {
            throw new ConjectureException(tooRare);
        }

        if (tally.DescribeUncertain() is { } uncertain)
        {
            Log.LabelUncertain(logger, uncertain);
        }
    }

    /// <summary>
    /// Says how long the strategies and the test took, unless the strategies were quick. Otherwise everyone looks for the reason in the code
    /// under test.
    /// </summary>
    /// <param name="data">The slow example.</param>
    /// <param name="total">How long it ran.</param>
    /// <param name="finishedLate">The deadline if the example finished, or <see langword="null"/> if the test still runs.</param>
    private static string DescribeSlowStrategy(ConjectureData data, TimeSpan total, TimeSpan? finishedLate = null)
    {
        var input = data.TimeForArguments;
        if (input < total / 10)
        {
            return "";
        }

        var rest = total > input ? total - input : TimeSpan.Zero;
        var start = finishedLate is null ? "Making" : "The first time, making";
        return $" {start} the input took {Milliseconds(input)}, and the test {Milliseconds(rest)}{(rest <= finishedLate ? ", so a strategy is slow" : "")}.";
    }

    private static string Milliseconds(TimeSpan time)
    {
        return $"{Math.Ceiling(time.TotalMilliseconds):0} ms";
    }

    private static ConjectureException DeadlineExceeded(TimeSpan deadline, string howLong, string? example)
    {
        var message = $"An example took longer than the deadline of {deadline.TotalMilliseconds:0} ms. {howLong}";
        return new(example is null ? message : message + Environment.NewLine + example);
    }

    private static ConjectureException TooManyRejections(long rejected, long tested, string lastReason, TimeSpan? timeLimit = null)
    {
        var stopped = timeLimit is { } limit ? $"The time limit of {Seconds(limit)} was up before an example was tested. " : "";
        return new($"{stopped}{Amount.Of(rejected, "example")} rejected and {tested} tested. Last reason: {lastReason}");
    }

    private static string DescribeCutShort(ConjectureSettings settings, long tested)
    {
        var asked = settings.Duration is { } duration ? $"Duration is {Seconds(duration)}" : $"MaxExamples is {settings.MaxExamples}";
        return $"The {NameLimit(settings)} was up after {Amount.Of(tested, "example")}, so the test stopped early. {asked}.";
    }

    private static string NameLimit(ConjectureSettings settings)
    {
        return settings.TimeLimit is { } own ? $"time limit of {Seconds(own)}" : "time limit of the property around this one";
    }

    private static string Seconds(TimeSpan time)
    {
        return string.Create(CultureInfo.InvariantCulture, $"{time.TotalSeconds:0.###} s");
    }

    private static Func<ConjectureData, Task> WrapSync(Action<ConjectureData> test)
    {
        return data => { test(data); return Task.CompletedTask; };
    }

    private static TestRunResult Fail(ShrinkResult shrunk, IReadOnlyList<IRNode> original, ulong? seed, long exampleCount)
    {
        return TestRunResult.Fail(shrunk.Nodes, original, seed, exampleCount, shrunk.ShrinkCount, shrunk.Failure, shrunk.WhyStopped, shrunk.Explanation, shrunk.Error);
    }

    /// <summary>Waits for <paramref name="example"/>, and returns <see langword="false"/> if it takes longer than <paramref name="limit"/>.</summary>
    private static async Task<bool> FinishesWithin(TimeSpan? limit, Task example)
    {
        if (ReferenceEquals(example, ExampleWatch.Blocked))
        {
            return false;
        }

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

    /// <summary>
    /// Looks for the smallest example that fails in the same way as <paramref name="failure"/>. The ones that fail in another way go to
    /// <paramref name="addOther"/>.
    /// </summary>
    private static async Task<ShrinkResult> ShrinkAsync(
        IReadOnlyList<IRNode> nodes,
        Exception failure,
        Func<ConjectureData, Task> test,
        ConjectureSettings settings,
        TimeBudget budget,
        string whyStopped,
        Func<IReadOnlyList<IRNode>, Exception, Task> addOther)
    {
        var smallestNodes = nodes;
        var smallestFailure = failure;
        if (failure is PropertyFailedException { IsHanging: true })
        {
            return new(nodes, 0, failure, "This example was not shrunk, because each try could go on until the test process ends.", null, null);
        }

        var origin = FailureOrigin.Of(failure);
        var started = Stopwatch.GetTimestamp();

        ShrinkState state = new(nodes, TryExample, settings.ShrinkTimeLimit);
        var finished = await Shrinker.ShrinkAsync(state, settings.Logger);
        var explanation = finished && settings.ExplainFailures && !budget.IsUsedUp ? await Explain() : null;
        return new(state.Nodes, state.ShrinkCount, smallestFailure, finished ? null : whyStopped, explanation, state.Error);

        async Task<Explanation?> Explain()
        {
            try
            {
                return await FailureExplainer.ExplainAsync(state.Nodes, RunExperiment, budget.AtMost(settings.ExplainTimeLimit), settings.FindConstants());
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

            var used = data.IRNodes;
            if (replay.Failure is null)
            {
                return new(replay.Status, used, []);
            }

            // The test may have used other values than the candidate has, so it can be larger than what we have.
            var isFirst = ReferenceEquals(candidate, nodes);
            if (!isFirst && !ShrinkHelper.IsSimpler(used, smallestNodes))
            {
                return new(Status.Valid, used, []);
            }

            if (!await IsSameFailure(replay.Failure))
            {
                // If even the first example fails in another way now, the test isn't repeatable, and that is no other bug.
                if (settings.ReportMultipleBugs && !isFirst)
                {
                    await addOther(used, replay.Failure);
                }

                return new(Status.Valid, used, []);
            }

            smallestNodes = used;
            smallestFailure = replay.Failure;
            return new(Status.Interesting, used, data.Collections);
        }

        async ValueTask<bool> IsSameFailure(Exception candidateFailure)
        {
            var candidateOrigin = FailureOrigin.Of(candidateFailure);
            if (candidateOrigin.IsSameAs(origin))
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

            return candidateOrigin.IsSameAs(origin);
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
        catch (Exception ex) when (ex is UnsatisfiedAssumptionException || data.FindKnownBug(ex) is not null)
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