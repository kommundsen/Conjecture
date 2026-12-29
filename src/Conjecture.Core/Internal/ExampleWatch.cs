// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Diagnostics;
using System.Reflection;
using System.Text;

namespace Conjecture.Internal;

/// <summary>Runs the examples of one test so that the input of one that crashes the process or never ends can still be shown.</summary>
internal sealed class ExampleWatch : IDisposable
{
    // One at a time, so that the last example on the screen is the one that ended the process.
    private static readonly SemaphoreSlim Gate = new(1, 1);

    // A property inside of that example must not wait for its own turn.
    private static readonly AsyncLocal<bool> HasTurn = new();

    private readonly ConjectureSettings settings;
    private readonly Func<ConjectureData, Task> test;
    private readonly MemberInfo? member;
    private readonly ExampleNote? note;
    private readonly byte[] id = [];
    private readonly ExampleThread? thread;

    internal ExampleWatch(ConjectureSettings settings, Func<ConjectureData, Task> test)
    {
        this.settings = settings;
        this.test = test;
        thread = settings.Deadline is not null && ExampleThread.IsPossible ? new() : null;
        if (settings.SaveExamples && settings.Test is { } member)
        {
            this.member = member;
            id = settings.Unfinished.IdOf(member);
            note = settings.Unfinished.Rent();
        }
    }

    /// <summary>What <see cref="Run"/> returns for an example that blocks its thread for longer than the deadline.</summary>
    internal static Task Blocked { get; } = new TaskCompletionSource().Task;

    /// <summary>
    /// How much longer to wait for an example that missed its deadline. If it still runs then, it is one that never ends. A short
    /// deadline gets at least a second, because a busy machine can hold up a thread for that long.
    /// </summary>
    internal static TimeSpan ExtraTimeFor(TimeSpan deadline)
    {
        return deadline > TimeSpan.FromSeconds(1) ? deadline : TimeSpan.FromSeconds(1);
    }

    internal Task Run(ConjectureData data)
    {
        if (note is not null)
        {
            data.StartNote(note, id);
        }

        return thread is null ? Test(data) : thread.Run(() => Test(data), settings.Deadline!.Value + data.ExtraTime) ?? Blocked;
    }

    /// <summary>
    /// Tries the examples again that ran when an earlier test process ended, and writes each to the error output first. The runners
    /// show that when the process crashes again. Returns the ones that ended this time.
    /// </summary>
    internal async Task<IReadOnlyList<IReadOnlyList<IRNode>>> RunUnfinished(Func<IReadOnlyList<IRNode>, ulong?, string>? describe)
    {
        List<IReadOnlyList<IRNode>> ended = [];
        if (member is null)
        {
            return ended;
        }

        foreach (var example in settings.Unfinished.Take(member))
        {
            // Someone who stops a run early has no problem to look at.
            if (example.StoppedAfter < settings.HangTimeLimit)
            {
                continue;
            }

            var isInside = HasTurn.Value;
            if (!isInside)
            {
                await Gate.WaitAsync();
                HasTurn.Value = true;
            }

            try
            {
                if (await RunAgain(example, describe, isInside))
                {
                    ended.Add(example.Nodes);
                }
            }
            finally
            {
                if (!isInside)
                {
                    HasTurn.Value = false;
                    Gate.Release();
                }
            }
        }

        return ended;
    }

    public void Dispose()
    {
        thread?.Dispose();
        if (note is not null)
        {
            settings.Unfinished.Return(note);
        }
    }

    private Task Test(ConjectureData data)
    {
        return settings.MemoryLimitMegabytes is { } limit ? TestWithin(limit, data) : test(data);
    }

    private async Task TestWithin(int megabytes, ConjectureData data)
    {
        AllocationMeter meter = new();
        try
        {
            await test(data);
        }
        finally
        {
            meter.Stop();
        }

        if (meter.Bytes > megabytes * 1048576L)
        {
            throw new MemoryLimitException(meter.Bytes, megabytes);
        }
    }

    private async Task<bool> RunAgain(UnfinishedExample example, Func<IReadOnlyList<IRNode>, ulong?, string>? describe, bool isInside)
    {
        var name = NameOf(member!);
        if (!example.HasValues)
        {
            StringBuilder message = new($"Conjecture: an earlier test process ended while {name} made the values of an example.");
            if (example.Seed is not null)
            {
                CounterexampleFormatter.AppendReproduceLine(message.AppendLine().Append("  "), example.Seed, hasAttribute: false);
            }

            WriteError(message.ToString());
            settings.Unfinished.WriteReport(message.ToString(), append: isInside);
            return false;
        }

        var introduction = $"Conjecture: an earlier test process ended during an example of {name}. It runs again now. If the process ends again, this is the input:";
        WriteError(introduction);
        using ExampleThread ownThread = new();
        var text = "";

        // Making the values can crash or hang too.
        _ = ownThread.Run(() =>
        {
            text = Describe(example, describe);
            return Task.CompletedTask;
        }, settings.HangTimeLimit);
        WriteError(text);
        settings.Unfinished.WriteReport(introduction + Environment.NewLine + text, append: isInside);

        // Not returned if the example goes on, so that the next run tries it again.
        var ownNote = settings.Unfinished.Rent();
        var data = ConjectureData.ForRecord(example.Nodes);
        data.Seed = example.Seed;
        if (ownNote is not null)
        {
            data.StartNote(ownNote, id);
        }

        var limit = settings.Deadline is { } deadline ? deadline + ExtraTimeFor(deadline) : settings.HangTimeLimit;
        var started = Stopwatch.GetTimestamp();
        var run = ownThread.Run(() =>
        {
            CurrentExample.Data.Value = data;
            return test(data);
        }, limit);
        var left = limit - Stopwatch.GetElapsedTime(started);
        var ends = run is not null && await Task.WhenAny(run, Task.Delay(left > TimeSpan.Zero ? left : TimeSpan.Zero)) == run;
        if (!isInside)
        {
            settings.Unfinished.DeleteReport();
        }

        if (!ends)
        {
            throw new ConjectureException(
                $"An example didn't finish within {limit.TotalSeconds:0.###} seconds. An earlier test process ended while it ran." + Environment.NewLine
                + "It never ends, or it is slow. If it is only slow, set a longer Deadline." + Environment.NewLine
                + "It can't be stopped, so it goes on until the test process ends, and can slow down other tests." + Environment.NewLine
                + text);
        }

        // Its failure, if it has one, comes again when the test tries it as a saved example.
        _ = run!.Exception;
        data.Freeze();
        if (ownNote is not null)
        {
            settings.Unfinished.Return(ownNote);
        }

        WriteError("Conjecture: that example ended this time.");
        return true;
    }

    /// <summary>The name of the test. A lambda is called after the method that it is in, and is in a nested class.</summary>
    private static string NameOf(MemberInfo member)
    {
        var type = member as Type ?? member.ReflectedType ?? member.DeclaringType;
        var name = member is Type ? null : member.Name;
        if (name is ['<', ..] && name.IndexOf('>', StringComparison.Ordinal) is > 1 and var end)
        {
            name = name[1..end];
        }

        while (type is { Name: ['<', ..], DeclaringType: { } outer })
        {
            type = outer;
        }

        return name is null ? $"{type}" : type is null ? name : $"{type.FullName}.{name}";
    }

    private static string Describe(UnfinishedExample example, Func<IReadOnlyList<IRNode>, ulong?, string>? describe)
    {
        if (example.Commands.Count == 0 && describe is not null)
        {
            return describe(example.Nodes, example.Seed);
        }

        StringBuilder message = new();
        message.AppendLine("Commands that ran, with the last one unfinished:");
        for (var i = 0; i < example.Commands.Count; i++)
        {
            message.AppendLine($"  [{i}] {example.Commands[i]}");
        }

        CounterexampleFormatter.AppendReproduceLine(message, example.Seed, hasAttribute: false);
        return message.ToString();
    }

    /// <summary>Writes past <see cref="Console.Error"/>, because MSTest keeps that until the test ends.</summary>
    private static void WriteError(string message)
    {
        using var output = Console.OpenStandardError();
        output.Write(Encoding.UTF8.GetBytes(message + Environment.NewLine));
        output.Flush();
    }
}