// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Diagnostics;

using Conjecture.Internal;

namespace Conjecture.Core.Tests;

/// <summary>Calls that never end. Each one ends with its test here, because it would slow down the others.</summary>
public sealed class PropertyForAllSizesHangTests(ITestOutputHelper output) : IDisposable
{
    private static readonly Strategy<string> Pieces = Strategy.ElementOf(["{", "}", "=", "a", " "]);

    private readonly Lock isReading = new();
    private volatile bool isOver;

    public void Dispose()
    {
        isOver = true;
    }

    [Fact]
    public async Task CallThatNeverEnds_FailsWithTheItemsThatAreEnough()
    {
        var exception = await Assert.ThrowsAsync<PropertyFailedException>(
            () => Property.ForAllSizes(Pieces, pieces => Read(string.Concat(pieces)), options: Options(seed: 1, seconds: 5)));

        output.WriteLine(exception.Message);
        Assert.StartsWith("The method didn't finish within 5 seconds with ", exception.Message);
        Assert.Contains("3 of the items are enough: ", exception.Message);
        Assert.Contains("Input: [\"{\", \"=\", \"}\"]", exception.Message);
        Assert.EndsWith("Reproduce with: new GrowthOptions { Seed = 0x1 }", exception.Message);
    }

    [Fact]
    public async Task EveryCallNeverEnds_FailsWithTheWholeInput()
    {
        var exception = await Assert.ThrowsAsync<PropertyFailedException>(
            () => Property.ForAllSizes(Pieces, _ => Hang(), options: Options(seed: 1)));

        output.WriteLine(exception.Message);
        Assert.StartsWith("The method didn't finish within 2 seconds with 12 items.", exception.Message);
        Assert.Contains("Input: [\"", exception.Message);
        Assert.DoesNotContain("enough", exception.Message);
    }

    // The other calls wait for the lock then, so a part that doesn't end says nothing.
    [Fact]
    public async Task CallThatNeverEndsInALock_FailsWithTheWholeInput()
    {
        var exception = await Assert.ThrowsAsync<PropertyFailedException>(
            () => Property.ForAllSizes(
                Pieces,
                pieces =>
                {
                    lock (isReading)
                    {
                        Read(string.Concat(pieces));
                    }
                },
                options: Options(seed: 1)));

        output.WriteLine(exception.Message);
        Assert.DoesNotContain("enough", exception.Message);
        Assert.Contains("Input: [\"", exception.Message);
    }

    [Fact]
    public async Task CallThatNeverEnds_WhenTheTestMakesTheInput_FailsWithTheSize()
    {
        var exception = await Assert.ThrowsAsync<PropertyFailedException>(
            () => Property.ForAllSizes(static size => size, size => HangIf(size > 100), options: Options()));

        output.WriteLine(exception.Message);
        Assert.Matches(@"^The method didn't finish within 2 seconds with \d{3} items\.", exception.Message);
        Assert.DoesNotContain("Input", exception.Message);
        Assert.DoesNotContain("Seed", exception.Message);
    }

    [Fact]
    public async Task CreateThatNeverEnds_SaysSo()
    {
        var exception = await Assert.ThrowsAsync<PropertyFailedException>(
            () => Property.ForAllSizes(
                size =>
                {
                    HangIf(size > 100);
                    return size;
                },
                static _ => { },
                options: Options()));

        Assert.StartsWith("create didn't finish within 2 seconds with ", exception.Message);
    }

    // The stack check runs the method on a thread of its own.
    [Fact]
    public async Task CallThatNeverEndsInTheStackCheck_Fails()
    {
        Assert.SkipUnless(StackDepth.IsSupported, "This system can't tell.");

        var exception = await Assert.ThrowsAsync<PropertyFailedException>(
            () => Property.ForAllSizes(
                static size => size, _ => HangIf(Thread.CurrentThread.Name == "Conjecture stack"), options: Options()));

        Assert.StartsWith("The method didn't finish within 2 seconds with ", exception.Message);
    }

    [Fact]
    public async Task CancelledToken_StopsDuringACall()
    {
        using CancellationTokenSource source = new(TimeSpan.FromMilliseconds(200));
        var clock = Stopwatch.StartNew();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => Property.ForAllSizes(Pieces, _ => Hang(), cancellationToken: source.Token));

        Assert.True(clock.Elapsed < TimeSpan.FromSeconds(15), $"It took {clock.Elapsed}.");
    }

    // A smaller value would take as long again, and leave another call that never ends.
    [Fact]
    public async Task CallThatNeverEnds_InAProperty_IsNotRunAgain()
    {
        var count = 0;

        var result = await TestRunner.RunAsync(new() { MaxExamples = 5, Seed = 1 }, data =>
        {
            count++;
            Strategy.Integers<int>().Generate(data);
            return Property.ForAllSizes(static size => size, _ => Hang(), options: Options());
        });

        Assert.False(result.Passed);
        Assert.Equal(1, count);
    }

    private static GrowthOptions Options(ulong? seed = null, int seconds = 2)
    {
        return new() { Seed = seed, CallTimeLimit = TimeSpan.FromSeconds(seconds) };
    }

    /// <summary>Goes on forever at a <c>{=}</c>, where it forgets to go to the next character.</summary>
    private void Read(string text)
    {
        for (var i = 0; i < text.Length; i++)
        {
            HangIf(string.CompareOrdinal(text, i, "{=}", 0, 3) == 0);
        }
    }

    private void HangIf(bool condition)
    {
        if (condition)
        {
            Hang();
        }
    }

    private void Hang()
    {
        while (!isOver)
        {
        }
    }
}
