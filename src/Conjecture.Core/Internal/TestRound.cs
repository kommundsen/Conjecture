// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

// Derived from the Python Hypothesis library.
// Original copyright: Copyright (c) 2013-present, David R. MacIver and contributors.

using System.Diagnostics;
using System.Reflection;
using System.Runtime.ExceptionServices;

using Microsoft.Extensions.Logging;

namespace Conjecture.Internal;

/// <summary>
/// One round of a test: tries random examples from one seed, looks for higher scores with the ones that have some, and reports the
/// failures.
/// </summary>
/// <param name="settings">How to run the test.</param>
/// <param name="budget">How much time is left.</param>
/// <param name="test">Runs one example.</param>
/// <param name="savedExamples">Where to save failing examples, if anywhere.</param>
/// <param name="describe">Shows an example in a message.</param>
/// <param name="rounds">What this round shares with the other ones of the test.</param>
internal sealed class TestRound(
    ConjectureSettings settings,
    TimeBudget budget,
    Func<ConjectureData, Task> test,
    SavedExamples? savedExamples,
    Func<IReadOnlyList<IRNode>, ulong?, string>? describe,
    TestRounds rounds)
{
    private readonly ILogger logger = rounds.ProgressLogger;
    private readonly ulong seed = rounds.Seed;
    private readonly SplittableRandom rng = new(rounds.Seed);
    private readonly CodeConstants? constants = settings.FindConstants();
    private readonly Stopwatch time = Stopwatch.StartNew();
    private readonly Stopwatch exampleTime = new();
    private readonly ExampleTally tally = rounds.Tally;
    private readonly long earlier = rounds.PassedCount;
    private readonly bool showsTested = settings.Logger.IsEnabled(LogLevel.Information);
    private readonly TimeSpan? deadline = settings.Deadline;
    private readonly DifferentFailures failures = FailureReporter.Collect(test, settings);
    private readonly Dictionary<string, (IReadOnlyList<IRNode> Nodes, double Score)> bestPerLabel = [];

    /// <summary>How many examples to try before the search for higher scores, if there are any scores.</summary>
    private readonly int generationBudget = settings.UseTargeting
        ? Math.Max(1, (int)(settings.MaxExamples * (1.0 - settings.TargetingProportion)))
        : settings.MaxExamples;

    /// <summary>How many examples passed or failed.</summary>
    private long valid;
    private long rejected;
    private string lastRejection = "";
    private bool hasWarnedOfRejections;

    /// <summary>Whether more examples would only measure the same thing again.</summary>
    private bool measuredEnough;

    /// <summary>When the search for other bugs ends, after the first failure.</summary>
    private TimeSpan otherBugsUntil;

    internal async Task<TestRunResult> RunAsync()
    {
        // The example of a property around this one isn't the current one any more.
        CurrentExample.Data.Value = null;
        await GenerateAsync();
        if (failures.Count > 0)
        {
            var failed = await ReportFailuresAsync();
            time.Stop();
            RecordDuration();
            return failed;
        }

        time.Stop();
        RecordDuration();
        Log.GenerationCompleted(logger, valid, rejected, time.Elapsed.TotalMilliseconds);
        if (tally.ExampleCount == 0)
        {
            throw TooManyRejections(rejected, valid, lastRejection, rounds.IsCutShort ? settings.TimeLimit : null);
        }

        if (showsTested && !rounds.IsTimed)
        {
            Log.Tested(logger, measuredEnough && valid < settings.MaxExamples
                ? $"{tally.Describe(rejected)}{Environment.NewLine}Stopped before {settings.MaxExamples}, because each one repeats the whole search of Property.ForAllSizes. One is usually enough: use [Fact], [Test] or [TestMethod] instead of [PropertyTest]."
                : tally.Describe(rejected));
        }

        return settings.UseTargeting && bestPerLabel.Count > 0 ? await TargetAsync() : TestRunResult.Pass(seed, valid);
    }

    /// <summary>Tries random examples until there are enough, or something else ends the search.</summary>
    private async Task GenerateAsync()
    {
        using var activity = ConjectureObservability.ActivitySource.StartActivity("PropertyTest.Generation");
        var maxAttempts = settings.MaxExamples * 200L;
        for (var attempts = 0L; attempts < maxAttempts; attempts++)
        {
            TimeSpan? timeLeft = failures.Count > 0 ? otherBugsUntil - time.Elapsed : null;
            if (IsDone(attempts, timeLeft) || !await TryExampleAsync(timeLeft))
            {
                break;
            }
        }

        activity?.SetTag("examples", valid);
        activity?.SetTag("failures", failures.Count);
        activity?.SetTag("rejections", rejected);
    }

    private bool IsDone(long attempts, TimeSpan? timeLeft)
    {
        // Stop when we've reached the generation budget AND have observations to target,
        // or when we've exhausted the full MaxExamples budget.
        var atGenerationBudget = valid >= generationBudget && bestPerLabel.Count > 0;
        var hasEnough = valid >= settings.MaxExamples || atGenerationBudget || measuredEnough;
        return (hasEnough && (rounds.IsTimed || failures.Count > 0 || !tally.NeedsMore()))
            || rounds.IsTimeUp
            || failures.IsFull
            || timeLeft <= TimeSpan.Zero
            // A property inside another one goes on until it has tested something, because the other one can't tell that it didn't.
            || ((budget.IsInside ? tally.ExampleCount : attempts) > 0 && rounds.StopsForLimit());
    }

    /// <summary>Runs one random example, and returns whether to go on with the next one.</summary>
    /// <param name="timeLeft">The time for other bugs, once there is a failure.</param>
    private async ValueTask<bool> TryExampleAsync(TimeSpan? timeLeft)
    {
        var data = ConjectureData.ForGeneration(rng.Split(), constants, showsTested);
        data.Seed = seed;
        CurrentExample.Data.Value = data;
        var extraTime = failures.Count == 0 && deadline is { } allowed ? settings.ExtraTimeFor(allowed, isFirst: tally.ExampleCount == 0, budget.Left) : TimeSpan.Zero;
        data.ExtraTime = extraTime;
        exampleTime.Restart();
        try
        {
            if (!await ExampleReplay.FinishesWithin(timeLeft < deadline || deadline is null ? timeLeft : deadline + extraTime, test(data)))
            {
                return failures.Count > 0 ? false : throw StillRuns(data, deadline!.Value, extraTime);
            }

            if (exampleTime.Elapsed > deadline)
            {
                await TryAgainAsync(data, exampleTime.Elapsed);
            }

            AddPassed(data);
            return true;
        }
        catch (Exception rejection) when (rejection is UnsatisfiedAssumptionException || data.FindKnownBug(rejection) is not null)
        {
            data.MarkInvalid();
            return AddRejected(data, rejection);
        }
        catch (Exception ex) when (ex is ConjectureException or TestStoppedException)
        {
            if (failures.Count > 0)
            {
                // The failure that was found says more.
                return false;
            }

            throw;
        }
        catch (Exception failure)
        {
            data.MarkInteresting();
            return await AddFailedAsync(data, failure);
        }
        finally
        {
            CurrentExample.Data.Value = null;
            data.Freeze();
        }
    }

    private void AddPassed(ConjectureData data)
    {
        valid++;
        tally.Add(data);

        // Without drawn values, each example is the same search again.
        measuredEnough = data.MeasuresTime && data.IRNodes.Count == 0 && time.Elapsed > settings.MeasuringTimeLimit;
        Instruments.ExamplesTotal.Add(1);
        foreach ((var label, var score) in data.Observations)
        {
            if (!bestPerLabel.TryGetValue(label, out var current) || score > current.Score)
            {
                bestPerLabel[label] = (data.IRNodes, score);
            }
        }
    }

    /// <summary>Counts an example that was rejected, and returns whether to go on.</summary>
    /// <exception cref="ConjectureException">Thrown when nearly every example is rejected.</exception>
    private bool AddRejected(ConjectureData data, Exception rejection)
    {
        var knownBug = data.FindKnownBug(rejection);
        lastRejection = knownBug is null ? rejection.Message : $"It failed with the known bug \"{knownBug}\".";
        if (knownBug is not null)
        {
            tally.AddKnownBugs(data, knownBug);
        }

        rejected++;
        rounds.Rejected++;
        Instruments.RejectionsTotal.Add(1);
        if (!hasWarnedOfRejections && valid > 0 && rejected > valid * settings.MaxUnsatisfiedRatio / 2)
        {
            hasWarnedOfRejections = true;
            Log.HighUnsatisfiedRatio(logger, rejected, valid, settings.MaxUnsatisfiedRatio);
        }

        return rejected <= Math.Max(valid, 1) * settings.MaxUnsatisfiedRatio
            || (failures.Count > 0 ? false : throw TooManyRejections(rejected, valid, lastRejection));
    }

    /// <summary>Keeps an example that failed, and returns whether to look for other bugs.</summary>
    private async ValueTask<bool> AddFailedAsync(ConjectureData data, Exception failure)
    {
        Instruments.ExamplesTotal.Add(1);
        valid++;
        if (failures.Count == 0)
        {
            // A small example says more than another bug, so shrinking gets at least half of the time that is left.
            otherBugsUntil = time.Elapsed + (budget.Left / 2 is { } half && half < settings.OtherBugsTimeLimit ? half : settings.OtherBugsTimeLimit);
        }

        await failures.Add(new(data.IRNodes, failure, earlier + valid));

        // Without drawn values, each example is the same. One that measures the time takes seconds.
        return settings.ReportMultipleBugs && data.IRNodes.Count > 0 && !data.MeasuresTime;
    }

    /// <summary>Changes the examples with the best scores to find higher ones. The labels take turns, one example each.</summary>
    private async Task<TestRunResult> TargetAsync()
    {
        using var activity = ConjectureObservability.ActivitySource.StartActivity("PropertyTest.Targeting");
        var budgetRemaining = settings.MaxExamples - generationBudget;
        SplittableRandom perturbRng = new(rng.NextUInt64());
        var labels = bestPerLabel.Keys.ToList();
        var targetingLabels = string.Join(", ", labels);
        Log.TargetingStarted(logger, targetingLabels);
        IReadOnlyList<IRNode>? failingNodes = null;
        Exception? failure = null;

        var climbers = labels.ToDictionary(label => label, label =>
            new HillClimber(bestPerLabel[label].Nodes, bestPerLabel[label].Score, label, Evaluate, perturbRng, logger));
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

        var scores = climbers.ToDictionary(static pair => pair.Key, static pair => pair.Value.Score);
        Log.TargetingCompleted(logger, targetingLabels, string.Join(", ", scores.Select(static pair => $"{pair.Key}:{pair.Value}")));
        foreach (var score in scores.Values)
        {
            Instruments.TargetingBestScore.Record(score);
        }

        activity?.SetTag("labels", targetingLabels);
        activity?.SetTag("best_score", scores.Values.Max());
        activity?.Stop();

        if (failingNodes is null)
        {
            return TestRunResult.Pass(seed, valid, scores);
        }

        // The one that failed is counted already.
        await failures.Add(new(failingNodes, failure!, rounds.PassedCount));
        return await ReportFailuresAsync();

        async Task<(Status, IReadOnlyDictionary<string, double>)> Evaluate(IReadOnlyList<IRNode> nodes)
        {
            var replay = await ExampleReplay.RunAsync(nodes, test, deadline);
            if (replay.Failure is not null)
            {
                failingNodes = nodes;
                failure = replay.Failure;
            }

            return (replay.Status, replay.Observations);
        }
    }

    private async Task<TestRunResult> ReportFailuresAsync()
    {
        Instruments.FailuresTotal.Add(1);
        var result = await FailureReporter.ReportAsync(failures, test, settings, budget, seed, savedExamples, notTried: []);
        Log.PropertyTestFailure(settings.Logger, result.ExampleCount, $"0x{seed:X}");
        return result;
    }

    private void RecordDuration()
    {
        if (!rounds.IsTimed)
        {
            Instruments.DurationSeconds.Record(time.Elapsed.TotalSeconds);
        }
    }

    private ConjectureException StillRuns(ConjectureData running, TimeSpan limit, TimeSpan extraTime)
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

    /// <summary>A busy machine can hold up any example, so only one that is slow twice fails the test.</summary>
    private async Task TryAgainAsync(ConjectureData slow, TimeSpan first)
    {
        var started = Stopwatch.GetTimestamp();
        var replay = await ExampleReplay.RunAsync([.. slow.IRNodes], test, deadline);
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
        var stopped = timeLimit is { } limit ? $"The time limit of {TestRunner.Seconds(limit)} was up before an example was tested. " : "";
        return new($"{stopped}{Amount.Of(rejected, "example")} rejected and {tested} tested. Last reason: {lastReason}");
    }
}