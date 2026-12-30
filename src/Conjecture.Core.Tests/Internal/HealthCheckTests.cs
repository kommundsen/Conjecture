// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Globalization;
using System.Text.RegularExpressions;

using Conjecture;
using Conjecture.Internal;
using Conjecture.Tests;

namespace Conjecture.Core.Tests.Internal;

public class HealthCheckTests
{
    [Fact]
    public async Task Run_TooManyUnsatisfiedAssumptions_ThrowsConjectureException()
    {
        // First call passes (valid=1), then all subsequent calls are unsatisfied.
        // With MaxUnsatisfiedRatio=1, the second unsatisfied (unsatisfied=2 > valid=1*1) throws.
        var callCount = 0;
        ConjectureSettings settings = new() { MaxExamples = 10, MaxUnsatisfiedRatio = 1, Seed = 1UL };

        await Assert.ThrowsAsync<ConjectureException>(async () =>
            await TestRunner.Run(settings, _ =>
            {
                callCount++;
                if (callCount > 1)
                {
                    throw new UnsatisfiedAssumptionException();
                }
            }));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(10)]
    public async Task Run_EveryExampleRejected_ThrowsWithTheReason(int maxExamples)
    {
        ConjectureSettings settings = new() { MaxExamples = maxExamples, Seed = 1UL };

        var ex = await Assert.ThrowsAsync<ConjectureException>(
            () => TestRunner.Run(settings, static _ => Property.Assume(false)));

        Assert.Contains("0 tested", ex.Message);
        Assert.Contains("assumption", ex.Message);
    }

    [Fact]
    public async Task Run_DeadlineIsPerExample_AllowsALongerRun()
    {
        ConjectureSettings settings = new() { MaxExamples = 30, Deadline = TimeSpan.FromMilliseconds(500) };

        var result = await TestRunner.RunAsync(settings, static _ => Task.Delay(25));

        Assert.True(result.Passed);
    }

    [Fact]
    public async Task Run_ExampleOverTheDeadline_ThrowsWithTheLimit()
    {
        ConjectureSettings settings = new() { MaxExamples = 5, Deadline = TimeSpan.FromMilliseconds(20) };

        var ex = await Assert.ThrowsAsync<ConjectureException>(
            () => TestRunner.Run(settings, static _ => Thread.Sleep(60)));

        Assert.Matches(@"deadline of 20 ms\. It took \d+ ms, and (\d+ ms|too long again) when it was tried again\.", ex.Message);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Run_ExampleOverTheDeadlineOnce_PassesWithAWarning(bool isAsync)
    {
        RecordingLogger logger = new();
        ConjectureSettings settings = new() { MaxExamples = 5, Deadline = TimeSpan.FromMilliseconds(300), Logger = logger };
        List<ulong> values = [];

        var result = await TestRunner.RunAsync(settings, async data =>
        {
            values.Add(data.NextInteger(0, ulong.MaxValue));
            if (values.Count == 2)
            {
                if (isAsync)
                {
                    await Task.Delay(500);
                }
                else
                {
                    Thread.Sleep(500);
                }
            }
        });

        Assert.True(result.Passed);
        Assert.Equal(5, result.ExampleCount);
        Assert.Equal(6, values.Count);
        Assert.Equal(values[1], values[2]);
        Assert.Contains(logger.Messages, static message => message.Contains("longer than the deadline of 300 ms, but only", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Run_FirstExampleOverTheDeadlineOnce_PassesWithoutAWarning()
    {
        RecordingLogger logger = new();
        ConjectureSettings settings = new() { MaxExamples = 5, Deadline = TimeSpan.FromMilliseconds(300), Logger = logger };
        var count = 0;

        var result = await TestRunner.Run(settings, _ => Thread.Sleep(++count == 1 ? 500 : 0));

        Assert.True(result.Passed);
        Assert.Equal(6, count);
        Assert.DoesNotContain(logger.Messages, static message => message.Contains("longer than the deadline", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(400, 0, true, true)]
    [InlineData(400, 200, true, false)]
    [InlineData(100, 300, true, false)]
    [InlineData(0, 200, false, false)]
    public async Task ForAll_ExampleOverTheDeadline_SaysHowLongASlowStrategyTook(int strategyTime, int testTime, bool showsBoth, bool saysThatAStrategyIsSlow)
    {
        var slow = Strategy.Compose(context =>
        {
            Thread.Sleep(strategyTime);
            return context.Generate(Strategy.Integers<int>());
        });

        var ex = await Assert.ThrowsAsync<ConjectureException>(() => Property.ForAll(
            slow, _ => Thread.Sleep(testTime), new ConjectureSettings { Deadline = TimeSpan.FromMilliseconds(100), SaveExamples = false }));

        var times = Regex.Match(ex.Message, @" The first time, making the input took (\d+) ms, and the test (\d+) ms(, so a strategy is slow)?\.");
        Assert.Equal(showsBoth, times.Success);
        Assert.Equal(saysThatAStrategyIsSlow, times.Groups[3].Success);
        if (showsBoth)
        {
            Assert.True(int.Parse(times.Groups[1].Value, CultureInfo.InvariantCulture) >= strategyTime - 20, ex.Message);
            Assert.True(int.Parse(times.Groups[2].Value, CultureInfo.InvariantCulture) >= testTime - 20, ex.Message);
        }
    }

    [Fact]
    public async Task ForAll_TestStillRunsAfterASlowStrategy_ShowsBothTimes()
    {
        var slow = Strategy.Compose(static context =>
        {
            Thread.Sleep(200);
            return context.Generate(Strategy.Integers<int>());
        });
        ConjectureSettings settings = new()
        {
            Deadline = TimeSpan.FromMilliseconds(100),
            LeastExtraTimeForFirst = TimeSpan.FromMilliseconds(500),
            SaveExamples = false,
        };

        var ex = await Assert.ThrowsAsync<ConjectureException>(() => Property.ForAll(slow, static _ => Task.Delay(10_000), settings));

        Assert.Matches(@"It still ran after 600 ms\. Making the input took 2\d\d ms, and the test [34]\d\d ms\.", ex.Message);
    }

    [Theory]
    [InlineData(1, true)]
    [InlineData(2, false)]
    public async Task Run_ExampleIsHeldUp_OnlyTheFirstOneGetsMoreTime(int heldUp, bool passes)
    {
        ConjectureSettings settings = new()
        {
            MaxExamples = 5,
            Deadline = TimeSpan.FromMilliseconds(300),
            LeastExtraTime = TimeSpan.FromMilliseconds(300),
        };
        var count = 0;

        var error = await Record.ExceptionAsync(() => TestRunner.Run(settings, _ => Thread.Sleep(++count == heldUp ? 2000 : 0)));

        Assert.Equal(passes, error is null);
        Assert.True(passes || error!.Message.Contains("It still ran after 600 ms.", StringComparison.Ordinal), error?.Message);
    }

    [Fact]
    public async Task Run_ExampleIsHeldUpForSecondsOnce_Passes()
    {
        ConjectureSettings settings = new() { MaxExamples = 5, Deadline = TimeSpan.FromMilliseconds(300) };
        var count = 0;

        var result = await TestRunner.Run(settings, _ => Thread.Sleep(++count == 2 ? 2000 : 0));

        Assert.True(result.Passed);
    }

    [Fact]
    public async Task Run_SlowExampleFailsWhenTriedAgain_ReportsThatFailure()
    {
        ConjectureSettings settings = new() { MaxExamples = 5, Deadline = TimeSpan.FromMilliseconds(300) };
        var count = 0;

        var result = await TestRunner.Run(settings, _ =>
        {
            count++;
            Thread.Sleep(count == 1 ? 500 : 0);
            Assert.Equal(1, count);
        });

        Assert.False(result.Passed);
        Assert.Equal(1, result.ExampleCount);
    }

    [Fact]
    public async Task Run_UnsatisfiedRatioWithinBudget_Passes()
    {
        var callCount = 0;
        ConjectureSettings settings = new() { MaxExamples = 10, MaxUnsatisfiedRatio = 2, Seed = 1UL };

        // Every other call is unsatisfied → ratio stays at 1, which is within budget of 2
        var result = await TestRunner.Run(settings, _ =>
        {
            callCount++;
            if (callCount % 2 == 0)
            {
                throw new UnsatisfiedAssumptionException();
            }
        });

        Assert.True(result.Passed);
    }

    [Fact]
    public async Task Run_MaxUnsatisfiedRatioSetting_IsRespected()
    {
        // MaxUnsatisfiedRatio=0 means zero tolerance — any unsatisfied assumption should fail
        ConjectureSettings settings = new() { MaxExamples = 10, MaxUnsatisfiedRatio = 0, Seed = 1UL };
        var callCount = 0;

        await Assert.ThrowsAsync<ConjectureException>(async () =>
            await TestRunner.Run(settings, _ =>
            {
                callCount++;
                if (callCount == 1)
                {
                    throw new UnsatisfiedAssumptionException();
                }
            }));
    }
}