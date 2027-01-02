// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Collections.Concurrent;
using System.Diagnostics;

public sealed class Interleaving
{
    private readonly IReadOnlyList<int> order;
    private readonly bool configureAwaitFalse;
    private readonly List<(string Name, TaskCompletionSource Source)> waiting = [];
    private readonly Ready ready = new();
    private readonly AsyncLocal<bool> inRun;
    private int turn;
    private int home; // the thread of Run
    private int elsewhere; // how many other threads run some of the work now
    private bool wentElsewhere;

    /// <summary>
    /// Takes one place for each number in order. Set configureAwaitFalse for code that uses ConfigureAwait(false),
    /// such as a library or HttpClient.
    /// </summary>
    public Interleaving(IReadOnlyList<int> order, bool configureAwaitFalse = false)
    {
        this.order = order;
        this.configureAwaitFalse = configureAwaitFalse;
        inRun = new(Moved);
    }

    /// <summary>The places in the order they went on.</summary>
    public List<string> Log { get; } = [];

    /// <summary>Waits here until it is this place's turn.</summary>
    public Task Point(string name)
    {
        TaskCompletionSource source = new();
        lock (waiting)
        {
            waiting.Add((name, source));
        }

        ready.Post(static _ => { }, null); // wakes Run, if this comes from another thread
        return source.Task;
    }

    /// <summary>
    /// Starts the work, and lets one waiting place at a time go on. 0, or no more numbers, takes the one that has waited longest.
    /// </summary>
    public void Run(params IEnumerable<Func<Task>> work)
    {
        var context = SynchronizationContext.Current;
        SynchronizationContext.SetSynchronizationContext(ready); // so that await comes back to this thread
        home = Environment.CurrentManagedThreadId;
        inRun.Value = true;
        try
        {
            var all = Task.WhenAll(work.Select(static start => start()).ToArray());
            // Unsafe, so that this line of Run doesn't count as work of yours in another thread.
            all.ConfigureAwait(false).GetAwaiter().UnsafeOnCompleted(() => ready.Post(static _ => { }, null));
            while (true)
            {
                while (ready.Work.TryTake(out var next))
                {
                    GoOn(next);
                }

                if (TakeTurn() is { } source)
                {
                    SynchronizationContext.SetSynchronizationContext(null); // so that ConfigureAwait(false) goes on at once
                    source.SetResult();
                    SynchronizationContext.SetSynchronizationContext(ready);
                }
                else if (all.IsCompleted)
                {
                    break;
                }
                else
                {
                    GoOn(WaitForOtherThreads());
                }
            }

            all.GetAwaiter().GetResult();
        }
        finally
        {
            inRun.Value = false;
            SynchronizationContext.SetSynchronizationContext(context);
            if (wentElsewhere)
            {
                Log.Add($"(some code went on in another thread: try configureAwaitFalse: {(configureAwaitFalse ? "false" : "true")})");
                wentElsewhere = false;
            }
        }
    }

    private void GoOn(Action next)
    {
        if (configureAwaitFalse)
        {
            SynchronizationContext.SetSynchronizationContext(null);
        }

        next();
        SynchronizationContext.SetSynchronizationContext(ready);
    }

    private Action WaitForOtherThreads()
    {
        var waited = Stopwatch.StartNew();
        Action? next;
        while (!ready.Work.TryTake(out next, 10))
        {
            // Wait longer while another thread still has something to do.
            var busy = Volatile.Read(ref elsewhere) > 0 || ThreadPool.PendingWorkItemCount > 0;
            if (waited.ElapsedMilliseconds >= (busy ? 1000 : 100))
            {
                throw new InvalidOperationException("Something waits for more than Point. Order so far: " + string.Join(", ", Log));
            }
        }

        return next;
    }

    private void Moved(AsyncLocalValueChangedArgs<bool> change)
    {
        if (change.ThreadContextChanged && change.PreviousValue != change.CurrentValue && Environment.CurrentManagedThreadId != home)
        {
            Interlocked.Add(ref elsewhere, change.CurrentValue ? 1 : -1);
            wentElsewhere = true;
        }
    }

    private TaskCompletionSource? TakeTurn()
    {
        lock (waiting)
        {
            if (waiting.Count == 0)
            {
                return null;
            }

            var next = turn < order.Count ? order[turn] % waiting.Count : 0;
            turn++;
            var (name, source) = waiting[next];
            waiting.RemoveAt(next);
            Log.Add(name);
            return source;
        }
    }

    // What await has made ready to go on, in the order it became ready.
    private sealed class Ready : SynchronizationContext
    {
        public BlockingCollection<Action> Work { get; } = [];

        public override void Post(SendOrPostCallback d, object? state)
        {
            Work.Add(() => d(state));
        }
    }
}
