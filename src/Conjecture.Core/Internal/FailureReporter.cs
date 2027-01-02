// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

// Derived from the Python Hypothesis library.
// Original copyright: Copyright (c) 2013-present, David R. MacIver and contributors.

using System.Diagnostics;
using System.Runtime.ExceptionServices;

namespace Conjecture.Internal;

/// <summary>Where the failing examples of a test are saved.</summary>
internal readonly record struct SavedExamples(ExampleDatabase Database, string TestId);

/// <summary>Finds the smallest example of each different failure, explains and saves it.</summary>
internal static class FailureReporter
{
    private readonly record struct ShrinkResult(
        IReadOnlyList<IRNode> Nodes, int ShrinkCount, Exception Failure, string? WhyStopped, Explanation? Explanation, Exception? Error);

    /// <summary>Makes an empty collection, which runs an example of <paramref name="test"/> again to compare two failures.</summary>
    internal static DifferentFailures Collect(Func<ConjectureData, Task> test, ConjectureSettings settings)
    {
        return new(async nodes =>
        {
            try
            {
                return (await ExampleReplay.RunAsync(nodes, test, settings.Deadline ?? settings.OtherBugsTimeLimit)).Failure;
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
    /// <param name="savedExamples">Where to save the examples, if anywhere.</param>
    /// <param name="notTried">Examples that were saved before and that still have to be.</param>
    internal static async Task<TestRunResult> ReportAsync(
        DifferentFailures failures,
        Func<ConjectureData, Task> test,
        ConjectureSettings settings,
        TimeBudget budget,
        ulong? seed,
        SavedExamples? savedExamples,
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
                ? $"Shrinking was stopped because the {TestRunner.NameLimit(settings)} was up."
                : $"Shrinking was stopped because it has a limit of {TestRunner.Seconds(settings.ShrinkTimeLimit)}.";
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

        if (savedExamples is { } context)
        {
            context.Database.SaveAll(context.TestId, [.. results.Select(static result => result.Counterexample!), .. notTried]);
            Instruments.DatabaseSavesTotal.Add(1);
        }

        return TestRunResult.WithOtherFailures(results[0], results.Skip(1));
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
        var smallestInside = int.MaxValue;
        settings.OnCounterexample?.Invoke(nodes, failure);
        if (failure is PropertyFailedException { IsHanging: true })
        {
            return new(nodes, 0, failure, "This example was not shrunk, because each try could go on until the test process ends.", null, null);
        }

        var origin = FailureOrigin.Of(failure);
        var started = Stopwatch.GetTimestamp();

        ExceptionDispatchInfo? callbackFailure = null;
        ShrinkState state = new(nodes, TryExample, settings.ShrinkTimeLimit);
        var finished = await Shrinker.ShrinkAsync(state, settings.Logger);
        callbackFailure?.Throw();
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
                var replay = await ExampleReplay.RunAsync(data, test, settings.Deadline < timeLeft ? settings.Deadline : timeLeft);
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
            catch (TestStoppedException stopped)
            {
                if (stopped.IsCancellation)
                {
                    throw new ShrinkTimeLimitException();
                }

                // The test asked to be skipped, but it already failed.
                return new(Status.Valid, candidate, []);
            }
        }

        async ValueTask<ShrinkAttempt> FailsInTheSameWay(IReadOnlyList<IRNode> candidate)
        {
            var limit = TimeForExample();
            var data = ConjectureData.ForShrinking(candidate);
            var replay = await ExampleReplay.RunAsync(data, test, limit);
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
            // Fewer levels count before fewer nodes. Code that draws nothing at its deepest level needs more nodes for a smaller tree.
            var values = data.Nested;
            var inside = values.CountInsideOthers();
            if (!isFirst && (inside > smallestInside || (inside == smallestInside && !ShrinkHelper.IsSimpler(used, smallestNodes))))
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
            smallestInside = inside;
            smallestFailure = replay.Failure;
            if (!isFirst)
            {
                ReportSmaller();
            }

            return new(Status.Interesting, used, data.Collections, values);
        }

        void ReportSmaller()
        {
            try
            {
                settings.OnCounterexample?.Invoke(smallestNodes, smallestFailure);
            }
            catch (Exception ex)
            {
                // The shrinker takes any other exception for a bug of its own.
                callbackFailure = ExceptionDispatchInfo.Capture(ex);
                throw new ShrinkTimeLimitException();
            }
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
            var again = await ExampleReplay.RunAsync(smallestNodes, test, TimeForExample());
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

    private static TestRunResult Fail(ShrinkResult shrunk, IReadOnlyList<IRNode> original, ulong? seed, long exampleCount)
    {
        return TestRunResult.Fail(shrunk.Nodes, original, seed, exampleCount, shrunk.ShrinkCount, shrunk.Failure, shrunk.WhyStopped, shrunk.Explanation, shrunk.Error);
    }
}