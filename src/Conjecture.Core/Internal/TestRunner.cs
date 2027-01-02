// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

// Derived from the Python Hypothesis library.
// Original copyright: Copyright (c) 2013-present, David R. MacIver and contributors.

using System.Globalization;
using System.Runtime.ExceptionServices;

using Microsoft.Extensions.Logging;

namespace Conjecture.Internal;

internal static class TestRunner
{
    /// <summary>.NET can wait for 24 days at most. An example gets up to twice its deadline.</summary>
    private static readonly TimeSpan LongestDeadline = TimeSpan.FromDays(10);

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
        SavedExamples? database,
        Func<IReadOnlyList<IRNode>, ulong?, string>? describe)
    {
        settings = settings.Deadline > LongestDeadline ? settings with { Deadline = LongestDeadline } : settings;
        TimeBudget budget = new(settings.TimeLimit, CurrentExample.Data.Value?.Budget);
        using ExampleWatch watch = new(settings, run, budget);
        Func<ConjectureData, Task> test = watch.Run;
        var savedExamples = settings.SaveExamples && settings.Seed is null ? database : null;
        var unfinished = await watch.RunUnfinished(describe);
        var saved = savedExamples is { } context ? context.Database.Load(context.TestId) ?? [] : [];
        if (unfinished.Count > 0 || saved.Count > 0)
        {
            var failures = FailureReporter.Collect(test, settings);
            List<IReadOnlyList<IRNode>> notTried = [];
            foreach (var nodes in unfinished.Concat(saved))
            {
                if (failures.Count > 0 && (!settings.ReportMultipleBugs || budget.IsUsedUp))
                {
                    notTried.Add(nodes);
                    continue;
                }

                Instruments.DatabaseReplaysTotal.Add(1);
                var replay = await ExampleReplay.RunAsync(nodes, test, settings.Deadline);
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
                return await FailureReporter.ReportAsync(failures, test, settings, budget, seed: null, savedExamples, notTried);
            }

            if (saved.Count > 0)
            {
                savedExamples!.Value.Database.Delete(savedExamples.Value.TestId);
            }
        }

        return await RunGenerationCore(settings, budget, test, savedExamples, describe);
    }

    private static async Task<TestRunResult> RunGenerationCore(
        ConjectureSettings settings,
        TimeBudget budget,
        Func<ConjectureData, Task> test,
        SavedExamples? savedExamples,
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
                result = await new TestRound(settings, budget, test, savedExamples, describe, rounds).RunAsync();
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

                CheckTally(rounds.Tally, settings.Logger, describe);
            }

            rootActivity?.SetTag("test.status", result.Passed ? "pass" : "fail");
            return result;
        }
        finally
        {
            rootActivity?.Stop();
        }
    }

    /// <summary>Comes last, because a failing example says more than a rare label.</summary>
    private static void CheckTally(ExampleTally tally, ILogger logger, Func<IReadOnlyList<IRNode>, ulong?, string>? describe)
    {
        if (tally.HadFaults is false)
        {
            throw new ConjectureException(FaultRunner.NothingTested);
        }

        if (tally.DescribeFailure(describe) is { } outside)
        {
            throw new ConjectureException(outside);
        }

        if (tally.DescribeUncertain(describe) is { } uncertain)
        {
            Log.LabelUncertain(logger, uncertain);
        }
    }

    private static string DescribeCutShort(ConjectureSettings settings, long tested)
    {
        var asked = settings.Duration is { } duration ? $"Duration is {Seconds(duration)}" : $"MaxExamples is {settings.MaxExamples}";
        return $"The {NameLimit(settings)} was up after {Amount.Of(tested, "example")}, so the test stopped early. {asked}.";
    }

    internal static string NameLimit(ConjectureSettings settings)
    {
        return settings.TimeLimit is { } own ? $"time limit of {Seconds(own)}" : "time limit of the property around this one";
    }

    internal static string Seconds(TimeSpan time)
    {
        return string.Create(CultureInfo.InvariantCulture, $"{time.TotalSeconds:0.###} s");
    }

    private static Func<ConjectureData, Task> WrapSync(Action<ConjectureData> test)
    {
        return data => { test(data); return Task.CompletedTask; };
    }
}