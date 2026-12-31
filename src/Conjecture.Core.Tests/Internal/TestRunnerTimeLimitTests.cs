// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Diagnostics;

using Conjecture.Internal;

using Microsoft.Extensions.Logging;

namespace Conjecture.Core.Tests.Internal;

public class TestRunnerTimeLimitTests
{
    private static readonly TimeSpan Short = TimeSpan.FromMilliseconds(300);

    // The examples would take a minute or more without the limit, so a busy machine has room.
    private static readonly TimeSpan FarTooLong = TimeSpan.FromSeconds(15);

    [Fact]
    public async Task TimeLimit_IsUpBeforeMaxExamples_PassesWithAWarning()
    {
        List<string> warnings = [];
        var examples = 0;

        var result = await TestRunner.Run(new() { TimeLimit = Short, MaxExamples = 1000, Logger = Collect(warnings) }, _ =>
        {
            examples++;
            Thread.Sleep(60);
        });

        Assert.True(result.Passed);
        Assert.InRange(examples, 1, 6);
        Assert.Equal($"The time limit of 0.3 s was up after {Amount.Of(examples, "example")}, so the test stopped early. MaxExamples is 1000.", Assert.Single(warnings));
    }

    [Fact]
    public async Task TimeLimit_IsNotReached_ChangesNothing()
    {
        List<string> warnings = [];
        var examples = 0;

        await TestRunner.Run(new() { TimeLimit = TimeSpan.FromMinutes(5), Logger = Collect(warnings) }, _ => examples++);

        Assert.Equal(100, examples);
        Assert.Empty(warnings);
    }

    [Fact]
    public async Task TimeLimit_IsUpBeforeTheFirstExample_RunsOne()
    {
        var examples = 0;

        await TestRunner.Run(new() { TimeLimit = TimeSpan.FromTicks(1) }, _ => examples++);

        Assert.Equal(1, examples);
    }

    [Fact]
    public async Task TimeLimit_IsUpAfterTheLastExample_WritesNoWarning()
    {
        List<string> warnings = [];

        await TestRunner.Run(new() { TimeLimit = TimeSpan.FromTicks(1), MaxExamples = 1, Logger = Collect(warnings) }, _ => { });

        Assert.Empty(warnings);
    }

    [Fact]
    public async Task TimeLimit_EveryExampleIsRejected_Fails()
    {
        var started = Stopwatch.GetTimestamp();

        var error = await Assert.ThrowsAsync<ConjectureException>(() => TestRunner.Run(new() { TimeLimit = Short, MaxUnsatisfiedRatio = 1000 }, _ =>
        {
            Thread.Sleep(60);
            Property.Assume(false);
        }));

        Assert.StartsWith("The time limit of 0.3 s was up before an example was tested. ", error.Message);
        Assert.True(Stopwatch.GetElapsedTime(started) < FarTooLong);
    }

    [Fact]
    public async Task TimeLimit_StopsShrinking()
    {
        var started = Stopwatch.GetTimestamp();

        var result = await TestRunner.Run(new() { TimeLimit = Short }, data => FailSlowly(data));

        Assert.False(result.Passed);
        Assert.NotNull(result.WhyShrinkingStopped);
        Assert.Null(result.Explanation);
        Assert.True(Stopwatch.GetElapsedTime(started) < FarTooLong, $"{Stopwatch.GetElapsedTime(started)}");
    }

    [Fact]
    public async Task TimeLimit_IsUpWhenAnExampleFails_ReportsItWithoutRunningItAgain()
    {
        var examples = 0;

        var result = await TestRunner.Run(new() { TimeLimit = TimeSpan.FromMilliseconds(1) }, data =>
        {
            examples++;
            data.NextInteger(0, 1000);
            Thread.Sleep(20);
            throw new InvalidOperationException("fail");
        });

        Assert.Equal(1, examples);
        Assert.Equal("fail", result.Failure?.Message);
        Assert.NotNull(result.WhyShrinkingStopped);
    }

    [Fact]
    public async Task TimeLimit_LeavesHalfOfTheTimeForShrinking()
    {
        var limit = TimeSpan.FromSeconds(2);

        // The search for other bugs could use all of the time, because it would run every example.
        var result = await TestRunner.Run(new() { TimeLimit = limit, MaxExamples = 100_000 }, data =>
        {
            var value = data.NextInteger(0, 1000);
            Thread.Sleep(1);
            Assert.True(value <= 5);
        });

        Assert.Equal([6UL], result.Counterexample!.Select(static node => node.Value));
    }

    [Fact]
    public async Task TimeLimit_StopsTargeting()
    {
        List<string> warnings = [];
        var examples = 0;

        await TestRunner.Run(new() { TimeLimit = TimeSpan.FromSeconds(1), MaxExamples = 1000, TargetingProportion = 0.99, Logger = Collect(warnings) }, data =>
        {
            if (++examples > 10)
            {
                Thread.Sleep(200);
            }

            data.RecordObservation("size", data.NextInteger(0, ulong.MaxValue));
        });

        Assert.InRange(examples, 10, 16);
        Assert.Single(warnings);
    }

    [Fact]
    public async Task TimeLimit_ShorterThanTheDuration_Wins()
    {
        List<string> warnings = [];
        var started = Stopwatch.GetTimestamp();

        await TestRunner.Run(new() { TimeLimit = Short, Duration = TimeSpan.FromMinutes(1), Logger = Collect(warnings) }, static data => data.NextInteger(0, 100));

        Assert.True(Stopwatch.GetElapsedTime(started) < FarTooLong);
        Assert.EndsWith("so the test stopped early. Duration is 60 s.", Assert.Single(warnings));
    }

    [Fact]
    public async Task TimeLimit_LongerThanTheDuration_WritesNoWarning()
    {
        List<string> warnings = [];

        await TestRunner.Run(new() { TimeLimit = TimeSpan.FromMinutes(5), Duration = Short, Logger = Collect(warnings) }, static data => data.NextInteger(0, 100));

        Assert.Empty(warnings);
    }

    [Fact]
    public async Task TimeLimit_AlsoEndsAPropertyInside()
    {
        var examples = 0;

        await TestRunner.RunAsync(new() { TimeLimit = Short }, _ => Property.ForAll(
            Strategy.Integers<int>(),
            _ =>
            {
                examples++;
                Thread.Sleep(60);
            },
            new() { MaxExamples = 1000 }));

        Assert.InRange(examples, 1, 6);
    }

    [Fact]
    public async Task TimeLimit_IsUpInsideAPropertyThatRejectsItsFirstExample_DoesNotFail()
    {
        var inner = 0;

        var result = await TestRunner.RunAsync(new() { TimeLimit = TimeSpan.FromTicks(1) }, _ => Property.ForAll(
            Strategy.Integers<int>(),
            _ => Property.Assume(++inner > 1)));

        Assert.True(result.Passed);
        Assert.Equal(2, inner);
    }

    [Fact]
    public async Task TimeLimit_SavedExample_GoesOnShrinkingInTheNextRun()
    {
        var folder = Directory.CreateTempSubdirectory();
        try
        {
            ExampleDatabase database = new(folder.FullName, TestOutputLogger.FromWriteLine(null));
            ConjectureSettings settings = new() { ReportMultipleBugs = false };

            var first = await TestRunner.Run(settings with { TimeLimit = Short }, data => FailSlowly(data), database, "test");
            var second = await TestRunner.Run(settings, data => FailSlowly(data, milliseconds: 0), database, "test");

            Assert.NotNull(first.WhyShrinkingStopped);
            Assert.Equal(first.Counterexample!.Select(static node => node.Value), second.OriginalCounterexample!.Select(static node => node.Value));
            Assert.Null(second.WhyShrinkingStopped);
        }
        finally
        {
            folder.Delete(recursive: true);
        }
    }

    [Fact]
    public async Task TimeLimit_HugeMaxExamples_StillRunsExamples()
    {
        // 200 times this is just above int.MaxValue.
        var result = await TestRunner.Run(new() { TimeLimit = Short, MaxExamples = 10_737_419, SaveExamples = false }, static _ => Assert.Fail("always"));

        Assert.False(result.Passed);
    }

    [Fact]
    public async Task TimeLimit_FirstExampleNeverEnds_DoesNotWaitTheUsualTimeForTheFirst()
    {
        ConjectureSettings settings = new()
        {
            TimeLimit = Short,
            Deadline = TimeSpan.FromMilliseconds(50),
            LeastExtraTime = TimeSpan.FromMilliseconds(500),
            LeastExtraTimeForFirst = TimeSpan.FromMinutes(1),
        };

        var error = await Assert.ThrowsAsync<ConjectureException>(
            () => TestRunner.RunAsync(settings, static _ => Task.Delay(Timeout.Infinite)).WaitAsync(FarTooLong));

        Assert.StartsWith("An example took longer than the deadline of 50 ms. It still ran after 550 ms.", error.Message);
    }

    [Theory]
    [InlineData(null, 30)]
    [InlineData(100, 30)]
    [InlineData(20, 19)]
    [InlineData(2, 5)]
    [InlineData(0, 5)]
    public void ExtraTimeFor_FirstExample_EndsWithTheLimitButIsNeverShorterThanForOthers(int? secondsLeft, int expected)
    {
        TimeSpan? left = secondsLeft is { } seconds ? TimeSpan.FromSeconds(seconds) : null;

        Assert.Equal(TimeSpan.FromSeconds(expected), new ConjectureSettings().ExtraTimeFor(TimeSpan.FromSeconds(1), isFirst: true, left));
        Assert.Equal(TimeSpan.FromSeconds(5), new ConjectureSettings().ExtraTimeFor(TimeSpan.FromSeconds(1), isFirst: false, left));
    }

    [Theory]
    [InlineData(300, 60_000, "Shrinking was stopped because the time limit of 0.3 s was up. A smaller example may exist.")]
    [InlineData(60_000, 300, "Shrinking was stopped because it has a limit of 0.3 s. A smaller example may exist.")]
    public async Task ShrinkingStops_MessageSaysWhichLimitEndedIt(int limit, int shrinkLimit, string expected)
    {
        ConjectureSettings settings = new()
        {
            TimeLimit = TimeSpan.FromMilliseconds(limit),
            ShrinkTimeLimit = TimeSpan.FromMilliseconds(shrinkLimit),
            ReportMultipleBugs = false,
        };

        var result = await TestRunner.Run(settings, static data => FailSlowly(data));

        Assert.Contains(expected, TestCaseHelper.BuildFailureMessage(result, []));
    }

    [Fact]
    public async Task ForAll_TimeLimitIsUp_ShowsAWarningWithTheNameOfTheTest()
    {
        await Property.ForAll(Strategy.Booleans(), static _ => Thread.Sleep(60), new() { TimeLimit = TimeSpan.FromMilliseconds(20) });

        var warning = Assert.Single(TestContext.Current.Warnings!);
        Assert.StartsWith(
            $"{typeof(TestRunnerTimeLimitTests).FullName}.{nameof(ForAll_TimeLimitIsUp_ShowsAWarningWithTheNameOfTheTest)}: The time limit of 0.02 s was up after 1 example",
            warning);
    }

    [Fact]
    public async Task ForAll_TimeLimitIsUpWithAnotherLogger_ShowsNoWarning()
    {
        List<string> warnings = [];

        await Property.ForAll(Strategy.Booleans(), static _ => Thread.Sleep(60), new() { TimeLimit = TimeSpan.FromMilliseconds(20), Logger = Collect(warnings) });

        Assert.Single(warnings);
        Assert.Empty(TestContext.Current.Warnings ?? []);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void TimeLimit_NotAboveZero_Throws(int seconds)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new ConjectureSettings { TimeLimit = TimeSpan.FromSeconds(seconds) });
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Deadline_NotAboveZero_Throws(int seconds)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new ConjectureSettings { Deadline = TimeSpan.FromSeconds(seconds) });
    }

    private static void FailSlowly(ConjectureData data, int milliseconds = 50)
    {
        // Every value has its own limit to find, which takes hundreds of calls.
        var isLarge = Enumerable.Range(0, 30).Select(_ => data.NextInteger(0, ulong.MaxValue)).ToList().TrueForAll(static value => value >= 1000);
        Thread.Sleep(milliseconds);
        Assert.False(isLarge);
    }

    private static WarningLogger Collect(List<string> warnings)
    {
        return new(warnings);
    }

    private sealed class WarningLogger(List<string> warnings) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull
        {
            return null;
        }

        public bool IsEnabled(LogLevel logLevel)
        {
            return true;
        }

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            if (logLevel == LogLevel.Warning)
            {
                warnings.Add(formatter(state, exception));
            }
        }
    }
}