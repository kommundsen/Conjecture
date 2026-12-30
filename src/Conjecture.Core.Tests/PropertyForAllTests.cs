// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using Conjecture.Internal;

namespace Conjecture.Core.Tests;

public sealed class PropertyForAllTests
{
    private static readonly Strategy<int> Numbers = Strategy.Integers<int>(0, 100);

    private static ConjectureSettings Settings(int maxExamples = 200)
    {
        return new() { MaxExamples = maxExamples, Seed = 1UL };
    }

    [Fact]
    public async Task ForAll_PassingAssertion_RunsEveryExample()
    {
        var count = 0;

        await Property.ForAll(Numbers, _ => { count++; }, Settings(20));

        Assert.Equal(20, count);
    }

    [Fact]
    public async Task ForAll_ThrowingAssertion_ShrinksAndKeepsTheFailure()
    {
        var ex = await Assert.ThrowsAsync<PropertyFailedException>(
            () => Property.ForAll(Numbers, value => Assert.True(value <= 5, $"{value} is too large"), Settings()));

        Assert.Contains("value = 6", ex.Message);
        Assert.Contains("Reproduce with: new ConjectureSettings { Seed = 0x1 }", ex.Message);
        Assert.DoesNotContain("is too large", ex.Message);
        Assert.Equal("6 is too large", ex.InnerException?.Message);
    }

    [Fact]
    public async Task ForAll_AssertionReturnsFalse_Fails()
    {
        var ex = await Assert.ThrowsAsync<PropertyFailedException>(
            () => Property.ForAll(Numbers, value => value <= 5, Settings()));

        Assert.Contains("value = 6", ex.Message);
    }

    [Fact]
    public async Task ForAll_CallReturnsValueTask_WaitsForIt()
    {
        static async ValueTask Check(int value)
        {
            await Task.Yield();
            Assert.True(value <= 5);
        }

        static async ValueTask<bool> IsSmall(int value)
        {
            await Task.Yield();
            return value <= 5;
        }

        Func<Task>[] runs =
        [
            () => Property.ForAll(Numbers, value => Check(value), Settings()),
            () => Property.ForAll(Numbers, Check, Settings()),
            () => Property.ForAll(Numbers, value => IsSmall(value), Settings()),
            () => Property.ForAll(Numbers, async value => await IsSmall(value), Settings()),
        ];

        foreach (var run in runs)
        {
            var ex = await Assert.ThrowsAsync<PropertyFailedException>(run);
            Assert.Contains("value = 6", ex.Message);
        }
    }

    [Fact]
    public async Task ForAll_AsyncAssertionThrows_Fails()
    {
        var ex = await Assert.ThrowsAsync<PropertyFailedException>(
            () => Property.ForAll(Numbers, async value =>
            {
                await Task.Yield();
                Assert.True(value <= 5);
            }, Settings()));

        Assert.Contains("value = 6", ex.Message);
    }

    [Fact]
    public async Task ForAll_AsyncAssertionReturnsFalse_Fails()
    {
        var ex = await Assert.ThrowsAsync<PropertyFailedException>(
            () => Property.ForAll(Numbers, value => Task.FromResult(value <= 5), Settings()));

        Assert.Contains("value = 6", ex.Message);
    }

    [Fact]
    public async Task ForAll_TaskOfFalseTypedAsTask_Fails()
    {
        static Task Assertion(int value)
        {
            return Task.FromResult(value <= 5);
        }

        await Assert.ThrowsAsync<PropertyFailedException>(() => Property.ForAll(Numbers, Assertion, Settings()));
    }

    [Fact]
    public async Task ForAll_FailsInsideAnotherProperty_CountsAsItsFailure()
    {
        var result = await TestRunner.RunAsync(
            Settings(),
            static _ => Property.ForAll(Numbers, static value => value < 0, Settings()));

        Assert.False(result.Passed);
    }

    [Fact]
    public async Task ForAll_UnsatisfiedAssumption_SkipsTheExample()
    {
        await Property.ForAll(Numbers, value =>
        {
            Property.Assume(value % 2 == 0);
            Assert.Equal(0, value % 2);
        }, Settings(20));
    }

    [Fact]
    public async Task ForAll_CancelledBeforeTheRun_RunsNothing()
    {
        var count = 0;

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => Property.ForAll(Numbers, _ => { count++; }, cancellationToken: new CancellationToken(canceled: true)));

        Assert.Equal(0, count);
    }

    [Fact]
    public async Task ForAll_CancelledDuringTheRun_ThrowsCancellationAndNoFalsifyingExample()
    {
        using CancellationTokenSource cts = new();
        var count = 0;

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => Property.ForAll(Numbers, _ =>
            {
                count++;
                cts.Cancel();
            }, Settings(), cts.Token));

        Assert.Equal(1, count);
    }
}