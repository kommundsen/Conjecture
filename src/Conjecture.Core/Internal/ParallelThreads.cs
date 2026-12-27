// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Diagnostics;

namespace Conjecture.Internal;

/// <summary>
/// The threads that one property uses for all its examples: one that runs the example, and two for the commands that
/// run in parallel. Waiting threads sleep, because spinning ones would slow down the other tests of a busy machine.
/// </summary>
internal sealed class ParallelThreads : IDisposable
{
    internal const int LaneCount = 2;

    // Enough to start both lanes at the same moment, and short enough when the machine is busy.
    private const int MaxSpins = 4000;

    private readonly Worker example;
    private readonly Worker[] lanes;
    private int ready;
    private long progress;
    private long ticks;

    internal ParallelThreads()
    {
        example = new("Conjecture example");
        lanes = [.. Enumerable.Range(0, LaneCount).Select(i => new Worker($"Conjecture thread {(char)('A' + i)}"))];
    }

    /// <summary>Goes up each time something finishes, so that a hanging command can be told from a slow example.</summary>
    internal long Progress => Interlocked.Read(ref progress);

    internal bool IsStopped { get; private set; }

    internal void ReportProgress()
    {
        Interlocked.Increment(ref progress);
    }

    /// <summary>
    /// The time, to tell which of two commands on different threads came first. In a browser, the clocks of two threads
    /// differ a bit, so this counts there. Elsewhere, sharing a counter would only change the timing of the commands.
    /// </summary>
    internal long Now()
    {
        return OperatingSystem.IsBrowser() ? Interlocked.Increment(ref ticks) : Stopwatch.GetTimestamp();
    }

    /// <summary>Runs <paramref name="work"/> on the thread for examples, without blocking the caller.</summary>
    internal Task RunExample(Action work)
    {
        TaskCompletionSource finished = new(TaskCreationOptions.RunContinuationsAsynchronously);
        example.Start(() =>
        {
            try
            {
                work();
                finished.SetResult();
            }
            catch (Exception ex)
            {
                finished.SetException(ex);
            }
        });
        return finished.Task;
    }

    /// <summary>Runs <paramref name="work"/> on all lanes at the same time.</summary>
    internal void RunOnLanes(Action<int> work)
    {
        Volatile.Write(ref ready, 0);
        for (var i = 0; i < lanes.Length; i++)
        {
            var lane = i;
            lanes[i].Start(() =>
            {
                WaitForOtherLanes();
                work(lane);
            });
        }

        foreach (var lane in lanes)
        {
            lane.Wait();
        }
    }

    internal void RunOnLane(int lane, Action work)
    {
        lanes[lane].Start(work);
        lanes[lane].Wait();
    }

    /// <summary>Ends the threads. One that hangs is left behind, and doesn't keep the process alive.</summary>
    public void Dispose()
    {
        IsStopped = true;
        example.Stop();
        foreach (var lane in lanes)
        {
            lane.Stop();
        }
    }

    private void WaitForOtherLanes()
    {
        Interlocked.Increment(ref ready);
        SpinWait spinner = new();
        for (var i = 0; i < MaxSpins && Volatile.Read(ref ready) < lanes.Length; i++)
        {
            // Short waits first, because a race often needs both to start within nanoseconds.
            if (i < MaxSpins / 2)
            {
                Thread.SpinWait(1);
            }
            else
            {
                spinner.SpinOnce(sleep1Threshold: -1);
            }
        }
    }

    private sealed class Worker
    {
        private readonly ManualResetEventSlim started = new();
        private readonly ManualResetEventSlim finished = new();
        private Action? work;
        private bool stopped;

        internal Worker(string name)
        {
            new Thread(Loop) { IsBackground = true, Name = name }.Start();
        }

        internal void Start(Action next)
        {
            finished.Reset();
            work = next;
            started.Set();
            if (Volatile.Read(ref stopped))
            {
                finished.Set();
            }
        }

        internal void Wait()
        {
            finished.Wait();
        }

        internal void Stop()
        {
            Volatile.Write(ref stopped, true);
            started.Set();
        }

        private void Loop()
        {
            while (true)
            {
                started.Wait();
                if (Volatile.Read(ref stopped))
                {
                    finished.Set();
                    return;
                }

                started.Reset();
                work!();
                finished.Set();
            }
        }
    }
}
