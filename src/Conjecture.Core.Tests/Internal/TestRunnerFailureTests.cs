// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Diagnostics;
using System.Runtime.CompilerServices;

using Conjecture;
using Conjecture.Internal;

using Microsoft.Extensions.Logging.Abstractions;

namespace Conjecture.Core.Tests.Internal;

/// <summary>What a failed run reports about the failure, and how shrinking treats other failures and slow examples.</summary>
public sealed class TestRunnerFailureTests
{
    private static ConjectureSettings Settings()
    {
        return new() { MaxExamples = 500, Seed = 1UL, SaveExamples = false };
    }

    [Fact]
    public async Task Run_Failure_BelongsToSmallestExample()
    {
        var result = await TestRunner.Run(Settings(), data =>
        {
            var value = data.NextInteger(0UL, 1000UL);
            Assert.True(value <= 5, $"{value} is too large");
        });

        Assert.Equal("6 is too large", result.Failure?.Message);
        Assert.Contains($"Xunit.Sdk.TrueException: 6 is too large", TestCaseHelper.BuildFailureMessage(result, []));
    }

    [Fact]
    public async Task Run_OtherExceptionTypeOnSmallerExample_IsNotReported()
    {
        var result = await TestRunner.Run(Settings(), data =>
        {
            var value = data.NextInteger(0UL, 1000UL);
            if (value > 500)
            {
                throw new InvalidOperationException("large");
            }

            if (value is > 5 and < 9)
            {
                throw new ArgumentException("small");
            }
        });

        // Seed 1 finds the large values first.
        Assert.IsType<InvalidOperationException>(result.Failure);
        Assert.Equal(501UL, result.Counterexample![0].Value);
    }

    [Fact]
    public async Task Run_SameAssertionOnAnotherLine_IsNotReported()
    {
        var result = await TestRunner.Run(Settings(), data =>
        {
            var value = data.NextInteger(0UL, 1000UL);
            Assert.True(value <= 500, "large");
            Assert.True(value is <= 5 or >= 9, "small");
        });

        Assert.Equal("large", result.Failure?.Message);
        Assert.Equal(501UL, result.Counterexample![0].Value);
    }

    [Fact]
    public async Task Run_FailureInsideWrappers_ComparesTheInnerException()
    {
        static void Wrap(Action action)
        {
            try
            {
                action();
            }
            catch (Exception ex)
            {
                throw new InvalidOperationException("wrapped", ex);
            }
        }

        var result = await TestRunner.Run(Settings(), data =>
        {
            var value = data.NextInteger(0UL, 1000UL);
            Wrap(() =>
            {
                Assert.True(value <= 500, "large");
                Assert.True(value is <= 5 or >= 9, "small");
            });
        });

        Assert.Equal(501UL, result.Counterexample![0].Value);
    }

    [Fact]
    public async Task Run_FailureInRecursiveCode_ShrinksToAnotherDepth()
    {
        [MethodImpl(MethodImplOptions.NoInlining)]
        static void Dive(ulong depth, ulong value)
        {
            if (depth == 0 && value > 5)
            {
                throw new InvalidOperationException();
            }

            if (depth > 0)
            {
                Dive(depth - 1, value);
            }
        }

        var result = await TestRunner.Run(Settings(), data => Dive(data.NextInteger(0UL, 50UL), data.NextInteger(0UL, 1000UL)));

        Assert.Equal([0UL, 6UL], result.Counterexample!.Select(static n => n.Value));
    }

    [Fact]
    public async Task RunAsync_ShrinkingTakesTooLong_ReportsSmallestSoFar()
    {
        var failures = 0;
        var settings = Settings() with { ShrinkTimeLimit = TimeSpan.FromMilliseconds(200), ReportMultipleBugs = false };
        var sw = Stopwatch.StartNew();

        var result = await TestRunner.RunAsync(settings, async data =>
        {
            // Every value has its own limit to find, which takes far more calls than there is time for.
            for (var i = 0; i < 100; i++)
            {
                if (data.NextInteger(0UL, ulong.MaxValue) < 1000)
                {
                    return;
                }
            }

            if (failures++ > 0)
            {
                await Task.Delay(20);
            }

            throw new InvalidOperationException("fail");
        });

        Assert.True(sw.Elapsed < TimeSpan.FromSeconds(10), $"Took {sw.Elapsed}");
        Assert.True(result.ShrinkingStopped);
        Assert.Contains("Shrinking was stopped", TestCaseHelper.BuildFailureMessage(result, []));
    }

    [Fact]
    public async Task Run_ShrinkingFinishes_DoesNotSayItWasStopped()
    {
        var result = await TestRunner.Run(Settings(), static _ => throw new InvalidOperationException("fail"));

        Assert.False(result.ShrinkingStopped);
        Assert.DoesNotContain("Shrinking was stopped", TestCaseHelper.BuildFailureMessage(result, []));
    }

    [Theory]
    [InlineData(100)]
    [InlineData(null)]
    public async Task RunAsync_SmallerExampleHangs_DoesNotHoldUpShrinking(int? deadlineMilliseconds)
    {
        var settings = Settings() with
        {
            Deadline = deadlineMilliseconds is { } ms ? TimeSpan.FromMilliseconds(ms) : null,
            // With a deadline, shrinking has to finish, also on a busy machine.
            ShrinkTimeLimit = TimeSpan.FromSeconds(deadlineMilliseconds is null ? 1 : 10),
        };
        var failed = false;

        var result = await TestRunner.RunAsync(settings, async data =>
        {
            var value = data.NextInteger(0UL, 1000UL);
            if (failed && value == 0)
            {
                await Task.Delay(Timeout.Infinite);
            }

            failed |= value > 500;
            Assert.True(value <= 500);
        }).WaitAsync(TimeSpan.FromSeconds(20));

        Assert.False(result.Passed);
        Assert.Equal(deadlineMilliseconds is null, result.ShrinkingStopped);
        if (deadlineMilliseconds is not null)
        {
            Assert.Equal(501UL, result.Counterexample![0].Value);
        }
    }

    [Fact]
    public async Task Run_TestThrowsTimeoutException_CountsAsFailure()
    {
        var result = await TestRunner.Run(Settings(), static _ => throw new TimeoutException("from the test"));

        Assert.Equal("from the test", result.Failure?.Message);
    }

    [Fact]
    public async Task ShrinkAsync_PassThrows_KeepsWhatItFoundAndGoesOn()
    {
        var calls = 0;
        ShrinkState state = new([IRNode.ForInteger(900, 0, 1000)], candidate =>
        {
            // Stands in for a bug in a pass. The first call only runs the original.
            if (++calls == 5)
            {
                throw new ArgumentException("bug");
            }

            return ValueTask.FromResult(candidate[0].Value > 5 ? Status.Interesting : Status.Valid);
        });

        Assert.True(await Conjecture.Internal.Shrinker.ShrinkAsync(state, NullLogger.Instance));
        Assert.Equal(6UL, state.Nodes[0].Value);
        Assert.Equal("bug", state.Error?.Message);
    }

    [Fact]
    public void BuildFailureMessage_ShrinkingRanIntoABug_ShowsSeedFailureAndBug()
    {
        var result = TestRunResult.Fail(
            [IRNode.ForInteger(6, 0, 10)], [IRNode.ForInteger(6, 0, 10)], 0x2A, 1, 0,
            new InvalidOperationException("too large"), shrinkingError: new ArgumentException("bug"));

        var message = TestCaseHelper.BuildFailureMessage(result, []);

        Assert.Contains("Seed = 0x2A", message);
        Assert.Contains("System.InvalidOperationException: too large", message);
        Assert.Contains("https://github.com/kommundsen/Conjecture/issues with this error:", message);
        Assert.Contains("System.ArgumentException: bug", message);
    }
}