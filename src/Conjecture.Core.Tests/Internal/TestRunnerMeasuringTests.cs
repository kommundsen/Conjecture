// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using Conjecture.Internal;

using Microsoft.Extensions.Logging;

namespace Conjecture.Core.Tests.Internal;

public class TestRunnerMeasuringTests
{
    private sealed class CollectingLogger : ILogger
    {
        internal List<string> Entries { get; } = [];

        public IDisposable? BeginScope<TState>(TState state)
            where TState : notnull
        {
            return null;
        }

        public bool IsEnabled(LogLevel logLevel)
        {
            return true;
        }

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            Entries.Add(formatter(state, exception));
        }
    }

    [Fact]
    public async Task TestThatMeasuresTime_StopsAfterTheTimeLimit()
    {
        var count = 0;

        var result = await TestRunner.RunAsync(Settings(TimeSpan.Zero), _ =>
        {
            count++;
            return Property.ForAllSizes(static size => size, static _ => { });
        });

        Assert.True(result.Passed);
        Assert.Equal(1, count);
    }

    [Theory]
    [InlineData(0, true)]
    [InlineData(1, false)]
    public async Task TestThatMeasuresTime_SaysWhyItStopped(int minutes, bool stops)
    {
        CollectingLogger logger = new();

        await TestRunner.Run(Settings(TimeSpan.FromMinutes(minutes)) with { Logger = logger }, static data => data.MeasuresTime = true);

        var summary = Assert.Single(logger.Entries, static entry => entry.StartsWith("Tested ", StringComparison.Ordinal));
        Assert.Equal(stops, summary.Contains("Stopped before 20, because each one repeats", StringComparison.Ordinal));
    }

    [Fact]
    public async Task TestThatMeasuresTime_IsRepeatedUntilTheTimeLimit()
    {
        var count = 0;

        await TestRunner.Run(Settings(TimeSpan.FromMinutes(1)), data =>
        {
            count++;
            data.MeasuresTime = true;
        });

        Assert.Equal(20, count);
    }

    [Fact]
    public async Task TestThatMeasuresTime_WithDrawnValues_GetsAllExamples()
    {
        var count = 0;

        await TestRunner.Run(Settings(TimeSpan.Zero), data =>
        {
            count++;
            data.MeasuresTime = true;
            Strategy.Booleans().Generate(data);
        });

        Assert.Equal(20, count);
    }

    [Fact]
    public async Task TestThatDoesNotMeasureTime_GetsAllExamples()
    {
        var count = 0;

        await TestRunner.Run(Settings(TimeSpan.Zero), _ => count++);

        Assert.Equal(20, count);
    }

    // Another run would be a new measurement, which takes seconds and can pass.
    [Fact]
    public async Task FailureWithoutDrawnValues_IsNotRunAgain()
    {
        var count = 0;
        FormatException failure = new("No.");

        var result = await TestRunner.Run(Settings(TimeSpan.Zero), _ =>
        {
            count++;
            throw failure;
        });

        Assert.Equal(1, count);
        Assert.Same(failure, result.Failure);
    }

    private static ConjectureSettings Settings(TimeSpan limit)
    {
        return new() { MaxExamples = 20, Seed = 1, MeasuringTimeLimit = limit };
    }
}
