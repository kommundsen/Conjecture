// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

namespace Conjecture.Core.Tests;

public sealed class PropertyFindCounterexampleTests
{
    private static readonly Strategy<int> Numbers = Strategy.Integers<int>(0, 100_000);
    private static readonly ConjectureSettings Settings = new() { MaxExamples = 200, Seed = 1UL };

    [Fact]
    public async Task FindCounterexample_TrueProperty_ReturnsNull()
    {
        var count = 0;

        var found = await Property.FindCounterexample(Numbers, _ => { count++; }, settings: Settings);

        Assert.Null(found);
        Assert.Equal(200, count);
    }

    [Fact]
    public async Task FindCounterexample_FalseProperty_ReturnsSmallestValueAndItsFailure()
    {
        var found = await Property.FindCounterexample(Numbers, n =>
        {
            if (n >= 1000)
            {
                throw new FormatException($"{n} is too large");
            }
        }, settings: Settings);

        Assert.NotNull(found);
        Assert.Equal(1000, found.Value);
        Assert.Equal("1000 is too large", Assert.IsType<FormatException>(found.Exception).Message);
        Assert.True(found.IsFullyShrunk);
        Assert.Equal("1000", found.ToString());
    }

    [Fact]
    public async Task FindCounterexample_EveryKindOfAssertion_FindsIt()
    {
        Counterexample<int>?[] all =
        [
            await Property.FindCounterexample(Numbers, n => n < 1000, settings: Settings),
            await Property.FindCounterexample(Numbers, async Task (n) => { await Task.Yield(); Assert.True(n < 1000); }, settings: Settings),
            await Property.FindCounterexample(Numbers, async Task<bool> (n) => { await Task.Yield(); return n < 1000; }, settings: Settings),
            await Property.FindCounterexample(Numbers, async ValueTask (n) => { await Task.Yield(); Assert.True(n < 1000); }, settings: Settings),
            await Property.FindCounterexample(Numbers, async ValueTask<bool> (n) => { await Task.Yield(); return n < 1000; }, settings: Settings),
        ];

        Assert.All(all, static found => Assert.Equal(1000, found?.Value));
    }

    [Fact]
    public async Task FindCounterexample_AssertionReturnsFalse_HasNoException()
    {
        List<Counterexample<int>> all = [];

        all.Add((await Property.FindCounterexample(Numbers, static n => n < 1000, all.Add, Settings))!);
        all.Add((await Property.FindCounterexample(Numbers, static n => Task.FromResult(n < 1000), all.Add, Settings))!);
        all.Add((await Property.FindCounterexample(Numbers, static n => ValueTask.FromResult(n < 1000), all.Add, Settings))!);
        all.Add((await Property.FindCounterexample(Numbers, static Task (n) => Task.FromResult(n < 1000), all.Add, Settings))!);

        Assert.True(all.Count > 4);
        Assert.All(all, static found => Assert.Null(found.Exception));
    }

    [Fact]
    public async Task FindCounterexample_CheckHasABugOfItsOwn_HasItsException()
    {
        int[] none = [];

        // The same type as the exception that Property.ForAll throws for false.
        var found = await Property.FindCounterexample(Numbers, n => n < 1000 || none.First() == n, settings: Settings);

        Assert.Equal(1000, found?.Value);
        Assert.IsType<InvalidOperationException>(found?.Exception);
    }

    [Fact]
    public async Task FindCounterexample_SomeValuesReturnFalseAndOthersThrow_StaysWithTheFirstKind()
    {
        int[] none = [];
        foreach (var seed in Enumerable.Range(1, 10))
        {
            List<bool> threw = [];

            await Property.FindCounterexample(
                Numbers, n => n < 1000 || (n % 2 == 0 && none.First() == n), c => threw.Add(c.Exception is not null), Settings with { Seed = (ulong)seed });

            Assert.Single(threw.Distinct());
        }
    }

    [Fact]
    public async Task FindCounterexample_AssertionChangesTheValue_ReturnsItUnchanged()
    {
        var found = await Property.FindCounterexample(Strategy.Lists(Numbers, minSize: 1), static list =>
        {
            list.Clear();
            return false;
        }, settings: Settings);

        Assert.Equal([0], found?.Value);
    }

    [Fact]
    public async Task FindCounterexample_WhileItShrinks_ReportsTheFirstAndEachSmallerOne()
    {
        List<Counterexample<int>> reported = [];
        List<int> failed = [];

        var found = await Property.FindCounterexample(Numbers, n =>
        {
            if (n >= 1000)
            {
                failed.Add(n);
                throw new FormatException($"{n}");
            }
        }, reported.Add, Settings);

        Assert.True(reported.Count > 1);
        Assert.Equal(failed[0], reported[0].Value);
        Assert.Equal(1000, reported[^1].Value);
        Assert.Equal(reported.Select(static c => c.Value).OrderDescending(), reported.Select(static c => c.Value));
        Assert.All(reported, static c => Assert.Equal($"{c.Value}", c.Exception?.Message));
        Assert.All(reported, static c => Assert.False(c.IsFullyShrunk));
        Assert.Equal(1000, found?.Value);
    }

    [Fact]
    public async Task FindCounterexample_OtherBugsExist_ReportsOnlyTheFirstOne()
    {
        List<Exception> failures = [];

        await Property.FindCounterexample(
            Numbers,
            static n => throw (n % 2 == 0 ? new FormatException() : new InvalidOperationException()),
            c => failures.Add(c.Exception!),
            Settings);

        Assert.Single(failures.Select(static f => f.GetType()).Distinct());
    }

    [Fact]
    public async Task FindCounterexample_CallbackThrows_StopsWithThatException()
    {
        var calls = 0;

        // The first call comes before shrinking, and the second one from inside it.
        foreach (var last in (int[])[1, 2])
        {
            calls = 0;
            var ex = await Assert.ThrowsAsync<FormatException>(() => Property.FindCounterexample(
                Numbers, static n => n < 1000, _ => { if (++calls == last) { throw new FormatException("mine"); } }, Settings));

            Assert.Equal("mine", ex.Message);
            Assert.Equal(last, calls);
        }
    }

    [Fact]
    public async Task FindCounterexample_CancelledWithoutCounterexample_Throws()
    {
        using CancellationTokenSource cts = new();
        var count = 0;

        var ex = await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Property.FindCounterexample(Numbers, _ =>
        {
            count++;
            cts.Cancel();
        }, settings: Settings, cancellationToken: cts.Token));

        Assert.Equal(cts.Token, ex.CancellationToken);
        Assert.Equal(1, count);
    }

    [Fact]
    public async Task FindCounterexample_CancelledWhileItShrinks_ReturnsTheSmallestSoFarAtOnce()
    {
        using CancellationTokenSource cts = new();
        List<int> reported = [];
        var runsAfterCancel = 0;

        var found = await Property.FindCounterexample(Numbers, n =>
        {
            runsAfterCancel += cts.IsCancellationRequested ? 1 : 0;
            return n < 1000;
        }, c =>
        {
            reported.Add(c.Value);
            if (reported.Count == 2)
            {
                cts.Cancel();
            }
        }, Settings, cts.Token);

        Assert.NotNull(found);
        Assert.Equal(reported[1], found.Value);
        Assert.Equal(2, reported.Count);
        Assert.False(found.IsFullyShrunk);
        Assert.Equal(0, runsAfterCancel);
    }

    [Fact]
    public async Task FindCounterexample_CodeFailsBecauseOfTheCancellation_IsNoCounterexample()
    {
        using CancellationTokenSource cts = new();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Property.FindCounterexample(Numbers, _ =>
        {
            cts.Cancel();
            return false;
        }, settings: Settings, cancellationToken: cts.Token));
    }

    [Fact]
    public async Task FindCounterexample_BugThrowsCancellationToo_KeepsTheOneFoundBeforeTheCancellation()
    {
        using CancellationTokenSource cts = new();

        // Every example fails in the same way after the cancellation, so the smallest one would look like a counterexample.
        var found = await Property.FindCounterexample(Numbers, n =>
        {
            if (n >= 1000 || cts.IsCancellationRequested)
            {
                throw new OperationCanceledException();
            }
        }, _ => cts.Cancel(), Settings, cts.Token);

        Assert.InRange(found!.Value, 1000, 100_000);
    }

    [Fact]
    public async Task FindCounterexample_TimeLimitIsUp_ReturnsTheSmallestSoFar()
    {
        var found = await Property.FindCounterexample(
            Strategy.Lists(Numbers, minSize: 5, maxSize: 50),
            static list =>
            {
                Thread.Sleep(20);
                return list.Sum() < 1000;
            },
            settings: Settings with { TimeLimit = TimeSpan.FromMilliseconds(200) });

        Assert.NotNull(found);
        Assert.True(found.Value.Sum() >= 1000);
        Assert.False(found.IsFullyShrunk);
    }

    [Fact]
    public async Task FindCounterexample_StrategyThrows_ThrowsInsteadOfReturningNoValue()
    {
        var calls = 0;

        var ex = await Assert.ThrowsAsync<PropertyFailedException>(() => Property.FindCounterexample(
            Numbers.Select(static n => n < 1000 ? n : throw new FormatException("bad strategy")), static _ => { }, _ => calls++, Settings));

        Assert.IsType<FormatException>(ex.InnerException);
        Assert.Contains("Seed = 0x1", ex.Message);
        Assert.Equal(0, calls);
    }

    [Fact]
    public async Task FindCounterexample_NothingFitsTheAssumption_Throws()
    {
        await Assert.ThrowsAsync<ConjectureException>(
            () => Property.FindCounterexample(Numbers, static _ => Property.Assume(false), settings: Settings));
    }
}