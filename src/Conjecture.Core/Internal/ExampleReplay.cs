// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

// Derived from the Python Hypothesis library.
// Original copyright: Copyright (c) 2013-present, David R. MacIver and contributors.

namespace Conjecture.Internal;

/// <summary>What happened when a recorded example ran again.</summary>
internal readonly record struct ReplayResult(
    Status Status, IReadOnlyDictionary<string, double> Observations, Exception? Failure, bool TimedOut = false);

/// <summary>Runs an example, or a recorded one again, for a limited time.</summary>
internal static class ExampleReplay
{
    /// <summary>Runs the test on a recorded example. An example that takes longer than <paramref name="limit"/> doesn't count as a failure.</summary>
    internal static Task<ReplayResult> RunAsync(IReadOnlyList<IRNode> nodes, Func<ConjectureData, Task> test, TimeSpan? limit)
    {
        return RunAsync(ConjectureData.ForRecord(nodes), test, limit);
    }

    internal static async Task<ReplayResult> RunAsync(ConjectureData data, Func<ConjectureData, Task> test, TimeSpan? limit)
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

    /// <summary>Waits for <paramref name="example"/>, and returns <see langword="false"/> if it takes longer than <paramref name="limit"/>.</summary>
    internal static async Task<bool> FinishesWithin(TimeSpan? limit, Task example)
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
}