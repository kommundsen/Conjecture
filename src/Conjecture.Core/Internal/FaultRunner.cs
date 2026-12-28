// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Diagnostics;
using System.Text;

namespace Conjecture.Internal;

/// <summary>Runs a test without a fault, and then once for each call that can fail and each way to fail.</summary>
internal sealed class FaultRunner(Func<Faults, Task> test, Func<Exception> exception, FaultKinds kinds, CancellationToken cancellationToken)
{
    /// <summary>Every call up to here fails once. Of the later ones, fewer and fewer do, so that many calls don't take forever.</summary>
    private const int CallsInFull = 100;

    private const int ShownCalls = 12;

    /// <summary>How long a run with a fault may take, plus ten times as long as the one without.</summary>
    internal TimeSpan ShortestLimit { get; init; } = TimeSpan.FromSeconds(10);

    internal async Task Run()
    {
        cancellationToken.ThrowIfCancellationRequested();

        Faults normal = new(new(0, FaultKind.Throws, exception));
        var clock = Stopwatch.StartNew();
        await test(normal);

        // A fault often makes a run shorter. One that takes much longer waits for something that never happens.
        var limit = ShortestLimit + (10 * clock.Elapsed);
        var undisposed = normal.FindUndisposed();
        foreach (var kind in FindKinds(normal.UsesCancellation))
        {
            // Ends at the first run without a fault, because the number of calls can differ from run to run.
            var call = 1;
            while (await RunWithFault(new(call, kind, exception), undisposed, limit))
            {
                call += Math.Max(1, call / CallsInFull);
            }
        }
    }

    private IEnumerable<FaultKind> FindKinds(bool usesCancellation)
    {
        var chosen = kinds == FaultKinds.Default ? FaultKinds.Exceptions | FaultKinds.Cancellation : kinds;
        if (chosen.HasFlag(FaultKinds.Exceptions))
        {
            yield return FaultKind.Throws;
        }

        if (chosen.HasFlag(FaultKinds.Cancellation) && usesCancellation)
        {
            yield return FaultKind.CancelsBefore;
            yield return FaultKind.CancelsAfter;
        }

        if (chosen.HasFlag(FaultKinds.LostAnswers))
        {
            yield return FaultKind.LosesAnswer;
        }
    }

    private async Task<bool> RunWithFault(FaultPlan plan, HashSet<string> undisposedWithoutFault, TimeSpan limit)
    {
        cancellationToken.ThrowIfCancellationRequested();

        Faults faults = new(plan);
        var assertions = NUnitAssertions.Failed;
        var assertionCount = assertions?.Count ?? 0;

        // On another thread, because a lock that was never released can block this one.
        var run = Task.Run(() => test(faults), CancellationToken.None);
        try
        {
            await (Debugger.IsAttached ? run : run.WaitAsync(limit, cancellationToken));
        }
        catch (TimeoutException) when (!run.IsCompleted)
        {
            SkipOrThrow(Fail(faults, $"The test didn't finish within {limit.TotalSeconds:0} seconds. Without the fault, it does.", null));
            return true;
        }
        catch (Exception e) when (faults.Injected && run.IsCompleted && e is not (UnsatisfiedAssumptionException or TestStoppedException))
        {
            NUnitAssertions.TakeBack(assertions, assertionCount);
            SkipOrThrow(Fail(faults, null, e));
            return true;
        }

        if (faults.Injected && faults.FindUndisposed().Except(undisposedWithoutFault).FirstOrDefault() is { } leak)
        {
            SkipOrThrow(Fail(faults, $"{leak} was never disposed. Without the fault, it is.", null));
        }

        return faults.Injected;
    }

    /// <summary>
    /// Goes on with the next call if the failure is a known bug. Rejecting the whole example would hide the calls after it, and a bug at
    /// one call often fails every example.
    /// </summary>
    private static void SkipOrThrow(PropertyFailedException failure)
    {
        if (CurrentExample.Data.Value?.SkipKnownBug(failure) != true)
        {
            throw failure;
        }
    }

    private static PropertyFailedException Fail(Faults faults, string? reason, Exception? failure)
    {
        StringBuilder message = new($"Fails when {faults.Description}:");
        message.AppendLine();
        if (reason is not null)
        {
            message.AppendLine(reason);
        }

        message.Append("Calls:");
        var calls = faults.CopyCalls();
        var fault = calls.TakeWhile(static call => !call.Contains("  <-- ", StringComparison.Ordinal)).Count();
        var first = Math.Max(0, Math.Min(fault - (ShownCalls / 2), calls.Count - ShownCalls));
        if (first > 0)
        {
            message.AppendLine().Append("  ...");
        }

        foreach (var (index, call) in calls.Index().Skip(first).Take(ShownCalls))
        {
            message.AppendLine().Append($"  {index + 1}. {call}");
        }

        if (first + ShownCalls < calls.Count)
        {
            message.AppendLine().Append("  ...");
        }

        return new(message.ToString(), failure);
    }
}
