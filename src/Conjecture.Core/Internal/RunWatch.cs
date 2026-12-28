// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Diagnostics;

namespace Conjecture.Internal;

/// <summary>A call of the method under test, or of the one that makes its input.</summary>
/// <param name="Caller">What was called, as in <see cref="RunFailedException.Thrower"/>.</param>
/// <param name="Size">The number of items.</param>
/// <param name="Input">The items.</param>
internal sealed record WatchedCall<TInput>(string Caller, int Size, TInput Input);

/// <summary>
/// Notices a call that never ends. .NET can't stop it, so it goes on in its thread until the process ends, and nobody waits for it.
/// </summary>
/// <param name="prepare">Makes what one run needs, and returns the run. Gets the number of items and the input.</param>
internal sealed class RunWatch<TInput>(Func<int, TInput, Action> prepare)
{
    /// <summary>
    /// The time is up after this many looks that see the same call. Looks count instead of time, because a computer that wakes up from
    /// sleep, or that is too busy to look, must not fail a test.
    /// </summary>
    private const int Looks = 30;

    private volatile WatchedCall<TInput>? current;
    private volatile bool isAbandoned;

    /// <summary>The input of the last run that ended.</summary>
    internal WatchedCall<TInput>? LastEnded { get; private set; }

    /// <summary>Does the same as the function that this watches.</summary>
    internal Action Prepare(int size, TInput input)
    {
        Action? run = null;
        Watch(new("create", size, input), () => run = prepare(size, input));
        WatchedCall<TInput> call = new("The method", size, input);
        return () =>
        {
            Watch(call, run!);
            LastEnded = call;
        };
    }

    /// <summary>
    /// Waits for work that makes calls. Returns the call that takes longer than <paramref name="limit"/>, or <see langword="null"/> when the
    /// work is done.
    /// </summary>
    internal async Task<WatchedCall<TInput>?> WaitFor(Task work, TimeSpan limit, CancellationToken cancellationToken)
    {
        WatchedCall<TInput>? seen = null;
        var looks = 0;
        while (await Task.WhenAny(work, Task.Delay(limit / Looks, CancellationToken.None)) != work)
        {
            var now = current;
            looks = now is not null && ReferenceEquals(now, seen) ? looks + 1 : 0;
            seen = now;

            // A developer who looks at a call takes as long as they want.
            if (looks == 0 || Debugger.IsAttached)
            {
                continue;
            }

            if (looks >= Looks || cancellationToken.IsCancellationRequested)
            {
                Abandon(work);
                cancellationToken.ThrowIfCancellationRequested();
                return now;
            }
        }

        await work;
        return null;
    }

    /// <summary>The call can still end, if it's only slow. Then the work stops too, and its exception is of no use.</summary>
    private void Abandon(Task work)
    {
        isAbandoned = true;
        _ = work.ContinueWith(static ended => ended.Exception, CancellationToken.None, TaskContinuationOptions.OnlyOnFaulted, TaskScheduler.Default);
    }

    private void Watch(WatchedCall<TInput> call, Action action)
    {
        if (isAbandoned)
        {
            throw new OperationCanceledException("Nobody waits for this any more.");
        }

        current = call;
        try
        {
            action();
        }
        finally
        {
            current = null;
        }
    }
}
