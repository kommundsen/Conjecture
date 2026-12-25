// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using Conjecture.Core;
using Conjecture.Core.Internal;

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
            () => TestRunner.Run(settings, static _ => Assume.That(false)));

        Assert.Contains("0 were tested", ex.Message);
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

        Assert.Contains("20 ms", ex.Message);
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