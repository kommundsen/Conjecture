// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Diagnostics;
using System.Globalization;

using Conjecture.Internal;

using Microsoft.Extensions.Logging;

namespace Conjecture.Core.Tests.Internal;

public class TestRunnerDurationTests
{
    private sealed class CollectingLogger : ILogger
    {
        public List<string> Entries { get; } = [];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull
        {
            return null;
        }

        public bool IsEnabled(LogLevel logLevel)
        {
            return true;
        }

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state,
            Exception? exception, Func<TState, Exception?, string> formatter)
        {
            Entries.Add(formatter(state, exception));
        }
    }

    private static readonly TimeSpan Short = TimeSpan.FromMilliseconds(200);

    [Fact]
    public async Task Duration_RunsUntilTheTimeIsUp()
    {
        var examples = 0;
        var started = Stopwatch.GetTimestamp();

        var result = await TestRunner.Run(new() { Duration = Short, MaxExamples = 10 }, data =>
        {
            data.NextInteger(0, 100);
            examples++;
        });

        Assert.True(result.Passed);
        Assert.True(Stopwatch.GetElapsedTime(started) >= Short);
        Assert.True(examples > 100, $"{examples} examples");
    }

    [Fact]
    public async Task Duration_ShorterThanOneRun_StopsInTheMiddle()
    {
        var examples = 0;

        await TestRunner.Run(new() { Duration = Short }, _ =>
        {
            Thread.Sleep(50);
            examples++;
        });

        Assert.InRange(examples, 1, 5);
    }

    [Fact]
    public async Task Duration_IsUpBeforeTheFirstExample_RunsOne()
    {
        var examples = 0;

        await TestRunner.Run(new() { Duration = TimeSpan.FromTicks(1) }, _ => examples++);

        Assert.Equal(1, examples);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(7UL)]
    public async Task Duration_FailureInALaterRound_HasASeedThatFindsItWithoutTheDuration(ulong? seed)
    {
        static void Rare(ConjectureData data)
        {
            if (data.NextInteger(0, 20_000) == 5)
            {
                throw new InvalidOperationException("rare");
            }
        }

        ConjectureSettings settings = new() { Seed = seed };
        var ran = 0;
        var ranUntilFailure = 0;
        var result = await TestRunner.Run(settings with { Duration = TimeSpan.FromSeconds(60) }, data =>
        {
            ran++;
            try
            {
                Rare(data);
            }
            catch (InvalidOperationException) when (ranUntilFailure == 0)
            {
                ranUntilFailure = ran;
                throw;
            }
        });
        var again = await TestRunner.Run(settings with { Seed = result.Seed }, Rare);

        Assert.False(result.Passed);
        Assert.False(again.Passed);
        Assert.Equal(ranUntilFailure, result.ExampleCount);
        Assert.InRange(again.ExampleCount, 1, 100);
        Assert.Equal(result.OriginalCounterexample, again.OriginalCounterexample);
    }

    [Theory]
    [InlineData(330)]
    [InlineData(390)]
    public async Task Duration_WithATarget_CountsAllExamplesUntilTheFailure(int failing)
    {
        var ran = 0;

        var result = await TestRunner.Run(new() { Seed = 1, Duration = TimeSpan.FromSeconds(60) }, data =>
        {
            data.RecordObservation("size", data.NextInteger(0, ulong.MaxValue));
            if (++ran == failing)
            {
                throw new InvalidOperationException("late");
            }
        });

        Assert.Equal(failing, result.ExampleCount);
    }

    [Fact]
    public async Task Duration_WithASeed_GivesTheSameExamplesEachTime()
    {
        Assert.Equal(await Values(), await Values());

        static async Task<List<ulong>> Values()
        {
            List<ulong> values = [];
            await TestRunner.Run(new() { Seed = 1, Duration = Short, MaxExamples = 5 }, data => values.Add(data.NextInteger(0, ulong.MaxValue)));
            Assert.Equal(200, values.Take(200).Distinct().Count());
            return values[..200];
        }
    }

    [Fact]
    public async Task Duration_WithATarget_StillEnds()
    {
        var result = await TestRunner.Run(new() { Duration = Short }, data => data.RecordObservation("size", data.NextInteger(0, 1000)));

        Assert.True(result.Passed);
    }

    [Fact]
    public async Task Duration_ThatRejectsEveryExample_Fails()
    {
        var error = await Assert.ThrowsAsync<ConjectureException>(() => TestRunner.Run(new() { Duration = Short }, _ => Property.Assume(false)));
        Assert.Contains("rejected and 0 tested", error.Message);
    }

    [Fact]
    public async Task Duration_WritesOneSummaryOfAllExamples()
    {
        CollectingLogger logger = new();
        var examples = 0;

        await TestRunner.Run(new() { Duration = Short, Logger = logger }, data =>
        {
            data.RecordObservation("size", data.NextInteger(0, 1000));
            examples++;
        });

        var summary = Assert.Single(logger.Entries, entry => entry.StartsWith("Tested ", StringComparison.Ordinal));
        Assert.True(int.Parse(summary.Split(' ')[1], CultureInfo.InvariantCulture) > 100, summary);
        Assert.Single(logger.Entries, entry => entry.StartsWith("Targeting started", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Duration_NotAboveZero_Throws(int seconds)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new ConjectureSettings { Duration = TimeSpan.FromSeconds(seconds) });
    }
}