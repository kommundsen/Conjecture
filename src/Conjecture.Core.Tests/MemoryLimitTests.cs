// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Runtime.CompilerServices;

namespace Conjecture.Tests;

public sealed class MemoryLimitTests
{
    private const int Megabyte = 1024 * 1024;

    private static readonly ConjectureSettings Settings = new() { SaveExamples = false, MaxExamples = 50, MemoryLimitMegabytes = 8 };

    [Fact]
    public async Task ForAll_ExampleOverTheLimit_FailsWithTheSmallestInput()
    {
        var failure = await Assert.ThrowsAsync<PropertyFailedException>(
            static () => Property.ForAll(Strategy.Integers(0, 1000), static megabytes => Allocate(megabytes >= 10 ? 10 : 0), Settings));

        Assert.Contains("value = 10", failure.Message);
        Assert.Matches(@"^The example allocated 10[.,]\d MB of memory, more than the limit of 8 MB\.$", failure.InnerException!.Message);
    }

    [Fact]
    public async Task ForAll_ExampleUnderTheLimit_Passes()
    {
        await Property.ForAll(Strategy.Integers(0, 1000), static _ => Allocate(7), Settings);
    }

    [Fact]
    public async Task ForAll_MemoryThatIsFreedAgain_Counts()
    {
        await AssertOverLimit(static () =>
        {
            for (var i = 0; i < 10; i++)
            {
                Allocate(1);
            }

            return Task.CompletedTask;
        });
    }

    [Fact]
    public async Task ForAll_MemoryFromOtherThreadsOfTheExample_Counts()
    {
        await AssertOverLimit(static () => Task.WhenAll(Enumerable.Range(0, 5).Select(static _ => Task.Run(static () => Allocate(2)))));
        await AssertOverLimit(static () =>
        {
            Thread thread = new(static () => Allocate(10));
            thread.Start();
            thread.Join();
            return Task.CompletedTask;
        });
    }

    [Fact]
    public async Task ForAll_MemoryAfterAnAwait_Counts()
    {
        await AssertOverLimit(static async () =>
        {
            Allocate(4);
            await Task.Yield();
            Allocate(3);
            await Task.Delay(1);
            Allocate(3);
        });
    }

    [Fact]
    public async Task ForAll_MemoryOfAPropertyInside_Counts()
    {
        await AssertOverLimit(static () => Property.ForAll(
            Strategy.Integers(0, 1000), static _ => Allocate(1), Settings with { MaxExamples = 10, MemoryLimitMegabytes = 1000 }));
    }

    [Fact]
    public async Task ForAll_MemoryOfOtherTests_DoesNotCount()
    {
        using CancellationTokenSource stop = new();
        Task other;
        using (ExecutionContext.SuppressFlow())
        {
            other = Task.Run(() =>
            {
                while (!stop.IsCancellationRequested)
                {
                    Allocate(4);
                }
            });
        }

        await Property.ForAll(Strategy.Integers(0, 1000), static _ => Task.Delay(1), Settings);
        await stop.CancelAsync();
        await other;
    }

    [Fact]
    public async Task ForAll_WithADeadline_StillHasTheLimit()
    {
        var failure = await Assert.ThrowsAsync<PropertyFailedException>(static () => Property.ForAll(
            Strategy.Integers(0, 1000), static _ => Allocate(10), Settings with { Deadline = TimeSpan.FromMinutes(1) }));

        Assert.Contains("more than the limit of 8 MB", failure.InnerException!.Message);
    }

    [Fact]
    public void MemoryLimitMegabytes_ZeroOrLess_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(static () => new ConjectureSettings { MemoryLimitMegabytes = 0 });
    }

    private static async Task AssertOverLimit(Func<Task> example)
    {
        var failure = await Assert.ThrowsAsync<PropertyFailedException>(() => Property.ForAll(Strategy.Integers(0, 1000), _ => example(), Settings));
        Assert.Contains("more than the limit of 8 MB", failure.InnerException!.Message);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void Allocate(int megabytes)
    {
        GC.KeepAlive(new byte[megabytes * Megabyte]);
    }
}