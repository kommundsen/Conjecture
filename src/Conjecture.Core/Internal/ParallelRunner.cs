// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Diagnostics;
using System.Globalization;
using System.Text;

namespace Conjecture.Internal;

/// <summary>
/// Runs commands on two threads against one system, and looks for an order that gives the same answers one at a time.
/// </summary>
internal sealed class ParallelRunner<TSystem, TCommand>(
    Func<TSystem> create,
    Strategy<TCommand> commands,
    Func<TSystem, TCommand, object?> run,
    int maxSteps,
    TimeSpan hangLimit,
    CancellationToken cancellationToken) : IDisposable
{
    // Two lanes of four commands have 70 orders.
    private const int MaxLaneLength = 4;
    private const int MaxShownOrders = 5;

    // A race doesn't show in every run. A candidate for shrinking gets more runs, because giving up too early ends in
    // an example that is larger than it has to be.
    private static readonly Repetition WhileSearching = new(100, TimeSpan.FromMilliseconds(25));
    private static readonly Repetition WhileShrinking = new(200, TimeSpan.FromMilliseconds(200));

    private ParallelThreads? threads;
    private bool isShrinking;
    private bool hungWhileShrinking;
    private Exception? lastException;
    private bool anyAnswer;

    /// <summary>What every command threw, or <see langword="null"/> if one of them gave an answer.</summary>
    internal Exception? OnlyException => anyAnswer ? null : lastException;

    internal async Task Run(ConjectureData data)
    {
        var example = Draw(data);
        data.NoteInput();
        if (hungWhileShrinking || example.Lanes.Any(static lane => lane.Count == 0))
        {
            return;
        }

        var current = threads ??= new();
        var check = current.RunExample(() => Check(example, current));
        if (await Finishes(check, current))
        {
            return;
        }

        current.Dispose();
        threads = null;
        if (isShrinking)
        {
            // The next candidates would most likely hang too, and each of them takes the whole limit.
            hungWhileShrinking = true;
            return;
        }

        throw new ConjectureException(FormatHang(example));
    }

    internal static string FormatFailure(TestRunResult result)
    {
        StringBuilder message = new();
        message.AppendLine($"Falsifying example found after {Amount.Of(result.ExampleCount, "example")} (shrunk {Amount.Of(result.ShrinkCount, "time")})");
        if (result.Failure is not RaceFoundException race)
        {
            CounterexampleFormatter.AppendReproduceLine(message, result.Seed, hasAttribute: false);
            CounterexampleFormatter.AppendShrinkingStopped(message, result);
            return message.ToString();
        }

        message.Append(race.Message);
        CounterexampleFormatter.AppendReproduceLine(message, result.Seed, hasAttribute: false);
        message.AppendLine().Append("The seed repeats the commands but not their timing, so the test can pass with it.");
        CounterexampleFormatter.AppendShrinkingStopped(message, result);
        return message.ToString();
    }

    /// <summary>Lists the commands of an example without running them.</summary>
    internal string DescribeExample(IReadOnlyList<IRNode> nodes, ulong? seed)
    {
        StringBuilder message = new();
        AppendSteps(message, Draw(ConjectureData.ForRecord(nodes)), static step => Format(step.Command));
        CounterexampleFormatter.AppendReproduceLine(message, seed, hasAttribute: false);
        return message.ToString();
    }

    public void Dispose()
    {
        threads?.Dispose();
    }

    private Example Draw(ConjectureData data)
    {
        Example example = new();
        var length = (int)data.NextInteger(0, (ulong)maxSteps);
        var starts = data.StartCollection(length);
        for (var i = 0; i < length; i++)
        {
            data.InsertCommandStart();

            // The simplest place comes first, so shrinking moves commands off the lanes when the race doesn't need them.
            var place = (int)data.NextInteger(0, ParallelThreads.LaneCount + 1);
            var command = commands.Generate(data);
            data.EndElement(starts, i);
            var lane = place - 2;
            var isOnLane = lane >= 0 && example.Lanes[lane].Count < MaxLaneLength;
            var steps = isOnLane ? example.Lanes[lane] : place == 1 ? example.After : example.Before;
            steps.Add(new(command, isOnLane ? lane : null));
        }

        data.EndCollection(starts, length);
        return example;
    }

    /// <summary>Waits for <paramref name="check"/>, and returns <see langword="false"/> if nothing finishes for a while.</summary>
    private async Task<bool> Finishes(Task check, ParallelThreads current)
    {
        while (true)
        {
            var before = current.Progress;
            using CancellationTokenSource stopTimer = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            if (await Task.WhenAny(check, Task.Delay(hangLimit, stopTimer.Token)) == check)
            {
                await stopTimer.CancelAsync();
                await check;
                return true;
            }

            if (cancellationToken.IsCancellationRequested)
            {
                Dispose();
                cancellationToken.ThrowIfCancellationRequested();
            }

            if (current.Progress == before && !Debugger.IsAttached)
            {
                return false;
            }
        }
    }

    private void Check(Example example, ParallelThreads current)
    {
        var repetition = isShrinking ? WhileShrinking : WhileSearching;
        var started = Stopwatch.GetTimestamp();
        for (var i = 0; i < repetition.Count && (i == 0 || Stopwatch.GetElapsedTime(started) < repetition.TimeLimit); i++)
        {
            if (current.IsStopped)
            {
                return;
            }

            RunInParallel(example, current);
            foreach (var step in example.Steps)
            {
                if (step.Answer is not ParallelAnswer.Thrown { Exception: var ex })
                {
                    anyAnswer = true;
                }
                else if (ex is UnsatisfiedAssumptionException)
                {
                    throw ex;
                }
                else
                {
                    lastException = ex;
                }
            }

            // Some correct types depend on the thread, such as ConcurrentBag. Changing threads is slow, so it comes second.
            OrderSearch search = new(this, example, current, onLanes: false);
            if (search.FindsOrder() || new OrderSearch(this, example, current, onLanes: true).FindsOrder())
            {
                continue;
            }

            ThrowIfNotRepeatable(example, current);
            isShrinking = true;
            throw new RaceFoundException(FormatRace(example, search.Differences));
        }
    }

    private void RunInParallel(Example example, ParallelThreads current)
    {
        example.Phase = "in parallel";
        foreach (var step in example.Steps)
        {
            step.IsRunning = false;
            step.Finished = 0;
        }

        WithNewSystem(current, system =>
        {
            RunAll(example.Before);
            current.RunOnLanes(lane => RunAll(example.Lanes[lane]));
            RunAll(example.After);

            void RunAll(List<Step> steps)
            {
                foreach (var step in steps)
                {
                    step.IsRunning = true;
                    step.Started = current.Now();
                    step.Answer = ParallelAnswer.Of(() => run(system, step.Command));
                    step.Finished = current.Now();
                    step.IsRunning = false;
                    current.ReportProgress();
                }
            }
        });
    }

    /// <summary>Runs the steps one at a time, until <paramref name="accept"/> refuses an answer.</summary>
    private void RunInOrder(Example example, IEnumerable<Step> order, ParallelThreads current, bool onLanes, Func<Step, object?, bool> accept)
    {
        example.Phase = "one at a time";
        WithNewSystem(current, system =>
        {
            foreach (var step in order)
            {
                object? answer = null;
                step.IsRunning = true;
                if (onLanes && step.Lane is { } lane)
                {
                    current.RunOnLane(lane, () => answer = ParallelAnswer.Of(() => run(system, step.Command)));
                }
                else
                {
                    answer = ParallelAnswer.Of(() => run(system, step.Command));
                }

                step.IsRunning = false;
                current.ReportProgress();
                if (!accept(step, answer))
                {
                    return;
                }
            }
        });
    }

    private void WithNewSystem(ParallelThreads current, Action<TSystem> use)
    {
        var system = create();
        current.ReportProgress();
        try
        {
            use(system);
        }
        finally
        {
            if (system is IAsyncDisposable asyncDisposable)
            {
                asyncDisposable.DisposeAsync().AsTask().GetAwaiter().GetResult();
            }
            else if (system is IDisposable disposable)
            {
                disposable.Dispose();
            }
        }
    }

    /// <summary>A command that answers with something random, or with the time, looks like a race and isn't one.</summary>
    private void ThrowIfNotRepeatable(Example example, ParallelThreads current)
    {
        List<object?> expected = [];
        RunInOrder(example, example.Steps, current, onLanes: false, (_, answer) =>
        {
            expected.Add(answer);
            return true;
        });

        var i = 0;
        string? difference = null;
        RunInOrder(example, example.Steps, current, onLanes: false, (step, answer) =>
        {
            var first = expected[i++];
            if (ParallelAnswer.AreEqual(first, answer))
            {
                return true;
            }

            difference = $"{Format(step.Command)} gave {ParallelAnswer.Format(first)} the first time and {ParallelAnswer.Format(answer)} the second time.";
            return false;
        });

        if (difference is not null)
        {
            throw new ConjectureException(
                "Property.ForAllParallel can't check these commands, because the same ones on a new system, one at a time, "
                + $"give different answers. {difference} Check that create returns a new system each time, that answers don't "
                + "contain random values or the time, and that Equals compares what is in them.");
        }
    }

    private static string Format(TCommand command)
    {
        return FormatterRegistry.Get<TCommand>()?.Format(command) ?? ValueDisplay.Format(command);
    }

    private static string FormatRace(Example example, IReadOnlyList<Difference> differences)
    {
        StringBuilder message = new();
        message.AppendLine("Two threads ran these commands, and no order of them gives the same answers one at a time:");
        AppendSteps(message, example, static step => $"{Format(step.Command)} → {ParallelAnswer.Format(step.Answer)}");
        message.AppendLine("One at a time, they give:");
        foreach (var difference in differences.Take(MaxShownOrders))
        {
            // The commands before are the same in every order, so they are left out unless one of them differs.
            var steps = difference.Order.Skip(Math.Min(example.Before.Count, difference.Order.Length - 1));
            var order = string.Join(", ", steps.Select(static step => $"{NameOf(step)}{Format(step.Command)}"));
            message.AppendLine($"  {order} → {ParallelAnswer.Format(difference.Answer)}, not {ParallelAnswer.Format(difference.Order[^1].Answer)}");
        }

        if (differences.Count > MaxShownOrders)
        {
            message.AppendLine($"  and {differences.Count - MaxShownOrders} more");
        }

        return message.ToString();

        static string NameOf(Step step)
        {
            return step.Lane is { } lane ? $"{(char)('A' + lane)}: " : "";
        }
    }

    private string FormatHang(Example example)
    {
        StringBuilder message = new();
        message.AppendLine(CultureInfo.InvariantCulture, $"Nothing finished for {hangLimit.TotalSeconds:0.###} seconds while these commands ran {example.Phase}:");
        AppendSteps(message, example, static step => Format(step.Command) + (step.IsRunning ? " ← still running" : ""));
        message.Append("It can be a deadlock, or a command that waits for another one. Set a longer Deadline if the commands are slow.");
        return message.ToString();
    }

    private static void AppendSteps(StringBuilder message, Example example, Func<Step, string> format)
    {
        Append("before", example.Before);
        for (var i = 0; i < example.Lanes.Length; i++)
        {
            Append($"thread {(char)('A' + i)}", example.Lanes[i]);
        }

        Append("after", example.After);

        void Append(string place, List<Step> steps)
        {
            foreach (var step in steps)
            {
                message.AppendLine($"  {place,-8}  {format(step)}");
            }
        }
    }

    private readonly record struct Repetition(int Count, TimeSpan TimeLimit);

    private readonly record struct Difference(Step[] Order, object? Answer);

    private sealed class Step(TCommand command, int? lane)
    {
        internal TCommand Command { get; } = command;

        internal int? Lane { get; } = lane;

        internal object? Answer { get; set; }

        internal long Started { get; set; }

        internal long Finished { get; set; }

        internal bool IsRunning { get; set; }
    }

    private sealed class Example
    {
        internal List<Step> Before { get; } = [];

        internal List<Step>[] Lanes { get; } = [.. Enumerable.Range(0, ParallelThreads.LaneCount).Select(static _ => new List<Step>())];

        internal List<Step> After { get; } = [];

        internal IEnumerable<Step> Steps => [.. Before, .. Lanes.SelectMany(static lane => lane), .. After];

        internal string Phase { get; set; } = "";
    }

    /// <summary>
    /// Tries the orders that keep the sequence of each lane, and in which a command that finished before another one
    /// started comes first.
    /// </summary>
    private sealed class OrderSearch(ParallelRunner<TSystem, TCommand> runner, Example example, ParallelThreads current, bool onLanes)
    {
        private readonly int laneSteps = example.Lanes.Sum(static lane => lane.Count);
        private readonly int[] next = new int[example.Lanes.Length];
        private readonly List<Step> order = [];

        // How many steps of the lanes gave the same answer in the last order. The orders that start with those and the
        // next one differ in the same place, so they need no run.
        private int same;

        internal List<Difference> Differences { get; } = [];

        internal bool FindsOrder()
        {
            if (order.Count == laneSteps)
            {
                return IsSame();
            }

            // The order in which the commands finished is most often the right one.
            foreach (var lane in Enumerable.Range(0, next.Length).Where(CanBeNext).OrderBy(lane => NextOf(lane)!.Finished).ToList())
            {
                order.Add(NextOf(lane)!);
                next[lane]++;
                var found = FindsOrder();
                next[lane]--;
                order.RemoveAt(order.Count - 1);
                if (found)
                {
                    return true;
                }

                if (same < order.Count)
                {
                    return false;
                }
            }

            return false;
        }

        private Step? NextOf(int lane)
        {
            return next[lane] < example.Lanes[lane].Count ? example.Lanes[lane][next[lane]] : null;
        }

        private bool CanBeNext(int lane)
        {
            return NextOf(lane) is { } step
                && !Enumerable.Range(0, next.Length).Any(other => NextOf(other) is { } first && first.Finished < step.Started);
        }

        private bool IsSame()
        {
            Step[] steps = [.. example.Before, .. order, .. example.After];
            var count = 0;
            object? different = null;
            runner.RunInOrder(example, steps, current, onLanes, (step, answer) =>
            {
                if (!ParallelAnswer.AreEqual(step.Answer, answer))
                {
                    different = answer;
                    return false;
                }

                count++;
                return true;
            });

            if (count == steps.Length)
            {
                return true;
            }

            same = count - example.Before.Count;
            Differences.Add(new(steps[..(count + 1)], different));
            return false;
        }
    }
}