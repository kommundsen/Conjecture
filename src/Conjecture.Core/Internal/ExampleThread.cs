// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Collections.Concurrent;
using System.Diagnostics;

namespace Conjecture.Internal;

/// <summary>
/// Runs examples on a thread of their own, so that the test can go on when one of them never ends. .NET can't stop a thread, so the
/// thread of such an example runs until the test process ends, and the next example gets a new one.
/// </summary>
internal sealed class ExampleThread : IDisposable
{
    private BlockingCollection<Action>? work;

    /// <summary>Whether an example can move to another thread. A test of a user interface on Windows needs its own.</summary>
    internal static bool IsPossible => !OperatingSystem.IsBrowser()
        && !Debugger.IsAttached
        && !(OperatingSystem.IsWindows() && Thread.CurrentThread.GetApartmentState() == ApartmentState.STA);

    /// <summary>
    /// Starts <paramref name="example"/> and blocks until it returns its task, as when it runs on this thread. Returns
    /// <see langword="null"/> if that takes longer than <paramref name="limit"/>.
    /// </summary>
    internal Task? Run(Func<Task> example, TimeSpan limit)
    {
        TaskCompletionSource<Task> started = new();
        var context = ExecutionContext.Capture();
        (work ??= StartThread()).Add(() =>
        {
            if (context is null)
            {
                Start();
            }
            else
            {
                ExecutionContext.Run(context, _ => Start(), null);
            }
        });

        if (started.Task.Wait(limit))
        {
            return started.Task.Result;
        }

        Dispose();
        return null;

        void Start()
        {
            Task task;
            try
            {
                task = example();
            }
            catch (Exception ex)
            {
                task = Task.FromException(ex);
            }

            started.SetResult(task);
        }
    }

    /// <summary>Ends the thread when it has nothing left to do.</summary>
    public void Dispose()
    {
        work?.CompleteAdding();
        work = null;
    }

    private static BlockingCollection<Action> StartThread()
    {
        BlockingCollection<Action> actions = [];
        Thread thread = new(() =>
        {
            foreach (var action in actions.GetConsumingEnumerable())
            {
                action();
            }
        })
        {
            IsBackground = true,
            Name = "Conjecture example",
        };
        thread.UnsafeStart();
        return actions;
    }
}