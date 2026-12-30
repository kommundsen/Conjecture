// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Diagnostics;
using System.Globalization;
using System.Reflection;
using System.Runtime.CompilerServices;

using Conjecture.Internal;

using Microsoft.Extensions.Logging.Abstractions;

namespace Conjecture.Core.Tests.Internal;

public sealed class UnfinishedExamplesTests : IDisposable
{
    private const string CrashVariable = "CONJECTURE_TEST_CRASH";

    private readonly string folder = Path.Combine(Path.GetTempPath(), $"conjecture-{Guid.NewGuid():N}");
    private readonly List<UnfinishedExamples> used = [];
    private volatile bool isOver;

    private string ReportPath => Path.Combine(folder, UnfinishedExamples.ReportName);

    private static MemberInfo ThisTest { get; } = typeof(UnfinishedExamplesTests);

    public void Dispose()
    {
        isOver = true;

        // Windows can't delete files that are open.
        used.ForEach(static examples => examples.Stop());
        if (Directory.Exists(folder))
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public void IRNode_HasTheSizeThatNotesUse()
    {
        Assert.Equal(32, Unsafe.SizeOf<IRNode>());
    }

    [Theory]
    [InlineData(3)]
    [InlineData(10_000)]
    public void Take_ProcessEndedDuringAnExample_ReturnsItsInputOnce(int count)
    {
        var data = LeaveUnfinished(data =>
        {
            Draw(data, count);
            data.NoteInput();
        }, seed: 42);

        UnfinishedExamples next = new(folder);
        var example = Assert.Single(next.Take(ThisTest));

        Assert.Equal(data.IRNodes.Select(static node => node.Value), example.Nodes.Select(static node => node.Value));
        Assert.Equal(42UL, example.Seed);
        Assert.Null(example.StoppedAfter);
        Assert.Empty(next.Take(ThisTest));
        Assert.Empty(new UnfinishedExamples(folder).Take(ThisTest));
    }

    [Fact]
    public void Take_AnotherTest_ReturnsNothingAndKeepsTheExample()
    {
        LeaveUnfinished(static data => data.NoteInput());

        Assert.Empty(new UnfinishedExamples(folder).Take(typeof(string)));

        Assert.Single(new UnfinishedExamples(folder).Take(ThisTest));
    }

    [Fact]
    public void Take_ProcessEndedBetweenExamples_ReturnsNothing()
    {
        LeaveUnfinished(static data =>
        {
            data.NextInteger(0, 9);
            data.NoteInput();
            data.Freeze();
        });

        Assert.Empty(new UnfinishedExamples(folder).Take(ThisTest));
    }

    [Fact]
    public void Take_ProcessIsAlive_ReturnsNothing()
    {
        UnfinishedExamples running = new(folder);
        using var note = running.Rent()!;
        StartExample(running, note, null).NoteInput();

        Assert.Empty(new UnfinishedExamples(folder).Take(ThisTest));
    }

    [Fact]
    public void Take_DamagedFile_ReturnsNothingAndDeletesIt()
    {
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, "a.note"), "text");
        File.WriteAllBytes(Path.Combine(folder, "b.note"), [.. Enumerable.Repeat((byte)255, 100_000)]);

        Assert.Empty(new UnfinishedExamples(folder).Take(ThisTest));

        Assert.Empty(Directory.GetFiles(folder));
    }

    [Fact]
    public void Take_CommandsRan_ReturnsThem()
    {
        LeaveUnfinished(static data =>
        {
            data.NextInteger(0, 9);
            data.NoteCommand("Push(1)");
            data.NextInteger(0, 9);
            data.NoteCommand("Pop");
        });

        var example = Assert.Single(new UnfinishedExamples(folder).Take(ThisTest));

        Assert.Equal(["Push(1)", "Pop"], example.Commands);
        Assert.Equal(2, example.Nodes.Count);
    }

    [Fact]
    public void Take_ValuesChangedAfterTheyWereNoted_ReturnsTheNewOnes()
    {
        LeaveUnfinished(static data =>
        {
            Draw(data, 3);
            data.NoteCommand("a");
            data.TruncateNodes(1);
            data.NextInteger(7, 7);
            data.ReplaceInteger(0, 5);
            data.NoteCommand("b");
        });

        var example = Assert.Single(new UnfinishedExamples(folder).Take(ThisTest));

        Assert.Equal([5UL, 7UL], example.Nodes.Select(static node => node.Value));
    }

    [Fact]
    public void Take_ProcessEndedWhileMakingValues_HasNoValues()
    {
        LeaveUnfinished(static data => data.NextInteger(0, 9), seed: 3);

        var example = Assert.Single(new UnfinishedExamples(folder).Take(ThisTest));

        Assert.False(example.HasValues);
        Assert.Equal(3UL, example.Seed);
    }

    [Fact]
    public void Stop_NothingRuns_LeavesNoFiles()
    {
        UnfinishedExamples examples = new(folder);
        examples.Return(examples.Rent()!);

        examples.Stop();

        Assert.Empty(Directory.GetFiles(folder));
    }

    [Fact]
    public void Stop_ExampleRuns_KeepsItWithItsTime()
    {
        UnfinishedExamples examples = new(folder);
        StartExample(examples, examples.Rent()!, null).NoteInput();

        examples.Stop();

        Assert.NotNull(Assert.Single(new UnfinishedExamples(folder).Take(ThisTest)).StoppedAfter);
    }

    [Fact]
    public async Task ForAll_AnEarlierProcessEnded_TriesThatInputFirst()
    {
        List<int> values = [];
        Action<int> test = value => values.Add(value);
        LeaveUnfinished(static data =>
        {
            Strategy.Integers<int>().Generate(data);
            data.NoteInput();
        }, test.Method, seed: 1);
        var expected = Strategy.Integers<int>().Generate(ConjectureData.ForGeneration(new SplittableRandom(1)));

        await Property.ForAll(Strategy.Integers<int>(), test, SettingsWith(new(folder)) with { MaxExamples = 5 });

        // Once to see whether it ends, and once as a saved example.
        Assert.Equal([expected, expected], values.Take(2));
        Assert.False(File.Exists(ReportPath));
        Assert.Equal(7, values.Count);
    }

    [Fact]
    public async Task ForAll_TheInputIsTriedAgain_IsInAFileMeanwhile()
    {
        List<string> reports = [];
        Action<int> test = _ => reports.Add(File.Exists(ReportPath) ? File.ReadAllText(ReportPath) : "");
        LeaveUnfinished(static data =>
        {
            Strategy.Integers(7, 7).Generate(data);
            data.NoteInput();
        }, test.Method, seed: 1);

        await Property.ForAll(Strategy.Integers(7, 7), test, SettingsWith(new(folder)) with { MaxExamples = 1 });

        Assert.Contains("ended during an example of", reports[0]);
        Assert.Contains("value = 7", reports[0]);
        Assert.Equal("", reports[1]);
    }

    [Fact]
    public void Rent_NoExampleIsLeft_DeletesTheReport()
    {
        new UnfinishedExamples(folder).WriteReport("text", append: false);
        Assert.True(File.Exists(ReportPath));

        using var note = new UnfinishedExamples(folder).Rent();

        Assert.False(File.Exists(ReportPath));
    }

    [Fact]
    public async Task ForAll_TheInputThrowsNow_ReportsAndShrinksIt()
    {
        Action<int> test = static value => Assert.InRange(value, int.MinValue, 9);
        LeaveUnfinished(static data =>
        {
            Strategy.Integers(100, 200).Generate(data);
            data.NoteInput();
        }, test.Method);

        var failure = await Assert.ThrowsAsync<PropertyFailedException>(
            () => Property.ForAll(Strategy.Integers(100, 200), test, SettingsWith(new(folder)) with { MaxExamples = 1 }));

        Assert.Contains("value = 100", failure.Message);
    }

    [Fact]
    public async Task ForAll_TheInputNeverEnds_FailsWithIt()
    {
        // Messages are the same in every culture, also in one with a decimal comma.
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("nb-NO");
        Action<int> test = _ => Loop();
        LeaveUnfinished(static data =>
        {
            Strategy.Integers(7, 7).Generate(data);
            data.NoteInput();
        }, test.Method);

        var failure = await Assert.ThrowsAsync<ConjectureException>(
            () => Property.ForAll(Strategy.Integers(7, 7), test, SettingsWith(new(folder)) with { HangTimeLimit = TimeSpan.FromMilliseconds(200) }));

        Assert.Contains("didn't finish within 0.2 seconds", failure.Message);
        Assert.Contains("value = 7", failure.Message);
    }

    [Fact]
    public async Task ForAll_StoppedEarlyByHand_DoesNotTryTheInput()
    {
        Action<int> test = static _ => { };
        UnfinishedExamples stopped = new(folder);
        StartExample(stopped, stopped.Rent()!, 1, test.Method).NoteInput();
        stopped.Stop();
        var count = 0;
        void Counting(int _) => count++;

        await Property.ForAll(Strategy.Integers<int>(), Counting, SettingsWith(new(folder)) with { MaxExamples = 5, Test = test.Method });

        Assert.Equal(5, count);
    }

    [Fact]
    public async Task ForAll_PropertyInsideAnother_BothHaveAnUnfinishedInput_DoesNotWaitForItself()
    {
        UnfinishedExamples next = new(folder);
        var settings = SettingsWith(next) with { MaxExamples = 1, HangTimeLimit = TimeSpan.FromSeconds(20) };
        Action<int> inner = static _ => { };
        Func<int, Task> outer = _ => Property.ForAll(Strategy.Integers(1, 1), inner, settings);
        foreach (var method in new[] { inner.Method, outer.Method })
        {
            LeaveUnfinished(static data =>
            {
                data.NextInteger(0, 0);
                data.NoteInput();
            }, method);
        }

        await Property.ForAll(Strategy.Integers(1, 1), outer, settings).WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task ForAll_SaveExamplesIsOff_WritesNothing()
    {
        await Property.ForAll(Strategy.Integers<int>(), static _ => { }, SettingsWith(new(folder)) with { SaveExamples = false });

        Assert.False(Directory.Exists(folder));
    }

    [Fact]
    public async Task ForAll_FolderCannotBeMade_StillTests()
    {
        await File.WriteAllTextAsync(folder, "a file", TestContext.Current.CancellationToken);
        var count = 0;

        try
        {
            await Property.ForAll(Strategy.Integers<int>(), _ => count++, SettingsWith(new(folder)) with { MaxExamples = 3 });
        }
        finally
        {
            File.Delete(folder);
        }

        Assert.Equal(3, count);
    }

    [Fact]
    public async Task ForAll_LoopThatNeverEnds_StopsAtTheDeadline()
    {
        var settings = SettingsWith(new(folder)) with { Deadline = TimeSpan.FromMilliseconds(200), LeastExtraTimeForFirst = TimeSpan.FromSeconds(1), Seed = 1 };

        var failure = await Assert.ThrowsAsync<ConjectureException>(() => Property.ForAll(Strategy.Integers(5, 5), _ => Loop(), settings));

        Assert.Contains("deadline of 200 ms", failure.Message);
        Assert.Contains("value = 5", failure.Message);
    }

    [Fact]
    public async Task ForAll_StrategyNeverEnds_SaysThatTheInputWasBeingMade()
    {
        var settings = SettingsWith(new(folder)) with { Deadline = TimeSpan.FromMilliseconds(200), LeastExtraTimeForFirst = TimeSpan.FromMilliseconds(300), Seed = 1 };
        var strategy = Strategy.Compose(ctx =>
        {
            var number = ctx.Generate(Strategy.Integers<int>());
            Loop();
            return number;
        });

        var failure = await Assert.ThrowsAsync<ConjectureException>(() => Property.ForAll(strategy, static _ => { }, settings));

        Assert.Equal(
            string.Join(
                Environment.NewLine,
                "An example took longer than the deadline of 200 ms. It still ran after 500 ms, while a strategy was still making the input. The test itself didn't start.",
                "Reproduce with: new ConjectureSettings { Seed = 0x1 }"),
            failure.Message);
    }

    [Fact]
    public async Task ForAll_CommandNeverEnds_ShowsTheCommands()
    {
        var settings = SettingsWith(new(folder)) with { Deadline = TimeSpan.FromMilliseconds(200), LeastExtraTimeForFirst = TimeSpan.FromMilliseconds(300), Seed = 1 };

        var failure = await Assert.ThrowsAsync<ConjectureException>(() => Property.ForAll(Strategy.StateMachineRuns(new EndlessMachine(Loop)), static _ => { }, settings));

        Assert.Contains("Commands that ran, with the last one unfinished:", failure.Message);
        Assert.Contains("  [1] \"go\"" + Environment.NewLine + "Reproduce with", failure.Message);
    }

    [Fact]
    public async Task ForAll_CandidateNeverEndsWhileShrinking_ReportsTheFailure()
    {
        var settings = SettingsWith(new(folder)) with { Deadline = TimeSpan.FromMilliseconds(100), Seed = 1 };

        var failure = await Assert.ThrowsAsync<PropertyFailedException>(() => Property.ForAll(Strategy.Integers(0, 1000), value =>
        {
            Assert.True(value <= 10, "too large");
            if (value == 0)
            {
                Loop();
            }
        }, settings));

        Assert.Contains("value = 11", failure.Message);
    }

    [Fact]
    public async Task ForAll_WithDeadline_KeepsTheAsyncLocalsOfTheTest()
    {
        AsyncLocal<string> name = new() { Value = "test" };

        await Property.ForAll(Strategy.Integers<int>(), _ => Assert.Equal("test", name.Value), SettingsWith(new(folder)) with { Deadline = TimeSpan.FromSeconds(10) });
    }

    [Fact]
    public async Task StackOverflow_NextRunShowsTheInput()
    {
        var first = await RunCrashingTest();
        var second = await RunCrashingTest();
        var third = await RunCrashingTest(crashes: false);

        Assert.DoesNotContain("value = 7", first);
        Assert.Contains("ended during an example of Conjecture.Core.Tests.Internal.UnfinishedExamplesTests.Crash", second);
        Assert.Contains("value = 7", second);
        Assert.Contains("that example ended this time", third);
    }

    /// <summary>Only does something in the process that <see cref="StackOverflow_NextRunShowsTheInput"/> starts.</summary>
    [Fact]
    public async Task Crash()
    {
        if (Environment.GetEnvironmentVariable(CrashVariable) is { } crash)
        {
            await Property.ForAll(Strategy.Integers(7, 7), value =>
            {
                if (crash == "yes")
                {
                    CallForever(value);
                }
            });
        }
    }

    private static int CallForever(int value)
    {
        return CallForever(value + 1) + value;
    }

    private static async Task<string> RunCrashingTest(bool crashes = true)
    {
        ProcessStartInfo start = new(Environment.GetEnvironmentVariable("DOTNET_HOST_PATH") ?? "dotnet")
        {
            ArgumentList = { typeof(UnfinishedExamplesTests).Assembly.Location, "-method", $"{typeof(UnfinishedExamplesTests).FullName}.{nameof(Crash)}" },
            RedirectStandardError = true,
            RedirectStandardOutput = true,
        };
        start.Environment[CrashVariable] = crashes ? "yes" : "no";
        using var process = Process.Start(start)!;
        var error = process.StandardError.ReadToEndAsync(TestContext.Current.CancellationToken);
        var output = await process.StandardOutput.ReadToEndAsync(TestContext.Current.CancellationToken);
        await process.WaitForExitAsync(TestContext.Current.CancellationToken);

        Assert.True(process.ExitCode == 0 != crashes, output + await error);
        return await error;
    }

    /// <summary>Never returns from its second command.</summary>
    private sealed class EndlessMachine(Action loop) : IStateMachine<int, string>
    {
        public int InitialState()
        {
            return 0;
        }

        public IEnumerable<Strategy<string>> Commands(int state)
        {
            yield return Strategy.Constant("go");
        }

        public int RunCommand(int state, string command)
        {
            if (state > 0)
            {
                loop();
            }

            return state + 1;
        }

        public void Invariant(int state)
        {
        }
    }

    private static void Draw(ConjectureData data, int count)
    {
        for (var i = 0; i < count; i++)
        {
            data.NextInteger(0, 1000);
        }
    }

    private ConjectureSettings SettingsWith(UnfinishedExamples unfinished)
    {
        used.Add(unfinished);
        return new() { Unfinished = unfinished, UseCodeConstants = false, Logger = NullLogger.Instance };
    }

    private static ConjectureData StartExample(UnfinishedExamples examples, ExampleNote note, ulong? seed, MemberInfo? test = null)
    {
        var data = ConjectureData.ForGeneration(new SplittableRandom(seed ?? 1));
        data.Seed = seed;
        data.StartNote(note, examples.IdOf(test ?? ThisTest));
        return data;
    }

    /// <summary>Does what <paramref name="run"/> does to an example, and then closes the file as when the process crashes.</summary>
    private ConjectureData LeaveUnfinished(Action<ConjectureData> run, MemberInfo? test = null, ulong? seed = null)
    {
        UnfinishedExamples examples = new(folder);
        using var note = examples.Rent()!;
        var data = StartExample(examples, note, seed, test);
        run(data);
        return data;
    }

    private void Loop()
    {
        while (!isOver)
        {
            Thread.SpinWait(100);
        }
    }
}