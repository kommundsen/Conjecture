// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using Conjecture.Internal;

namespace Conjecture.Core.Tests.Internal;

public class TestRunnerMeasuringTests
{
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
