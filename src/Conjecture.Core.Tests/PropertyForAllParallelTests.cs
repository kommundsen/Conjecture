// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Collections.Concurrent;
using System.Globalization;

using Conjecture.Internal;

namespace Conjecture.Core.Tests;

public class PropertyForAllParallelTests
{
    private enum Op { Add, Read }

    private static readonly Strategy<Op> Ops = Strategy.Enums<Op>();

    private static ConjectureSettings Settings(TimeSpan? deadline = null)
    {
        return new() { MaxExamples = 30, Seed = 1, Deadline = deadline };
    }

    [Fact]
    public async Task ForAllParallel_LostUpdate_ShrinksToTwoCommands()
    {
        var ex = await Assert.ThrowsAsync<PropertyFailedException>(
            () => Property.ForAllParallel(() => new RacyCounter(), Ops, static (counter, op) => op == Op.Add ? counter.Add() : counter.Count, settings: Settings()));

        Assert.Contains("thread A  Add → 0", ex.Message);
        Assert.Contains("thread B  Add → 0", ex.Message);
        Assert.Contains("A: Add, B: Add → 1, not 0", ex.Message);
        Assert.Contains("Seed = 0x1", ex.Message);
        Assert.DoesNotContain("before", ex.Message);
        Assert.DoesNotContain("after  ", ex.Message);
        Assert.Null(ex.InnerException);
    }

    [Fact]
    public async Task ForAllParallel_CommandWithoutAnswer_ShowsTheDamageAfterwards()
    {
        var ex = await Assert.ThrowsAsync<PropertyFailedException>(
            () => Property.ForAllParallel(
                () => new RacyCounter(),
                Ops,
                static (counter, op) =>
                {
                    if (op == Op.Read)
                    {
                        return counter.Count;
                    }

                    counter.Add();
                    return null;
                },
                settings: Settings()));

        Assert.Contains("Read → ", ex.Message);
    }

    [Fact]
    public async Task ForAllParallel_AsyncRace_Fails()
    {
        await Assert.ThrowsAsync<PropertyFailedException>(
            () => Property.ForAllParallel(
                static _ => Task.FromResult(new RacyCounter()),
                Ops,
                static async (counter, op, token) =>
                {
                    await Task.Yield();
                    return op == Op.Add ? counter.Add() : counter.Count;
                },
                settings: Settings()));
    }

    [Fact]
    public async Task ForAllParallel_ReturnedTask_ComparesItsResult()
    {
        await Property.ForAllParallel(
            static () => new ConcurrentDictionary<int, int>(),
            Strategy.Integers<int>(0, 3),
            static (dictionary, key) => key switch
            {
                0 => Task.FromResult(dictionary.Count),
                1 => ValueTask.FromResult(dictionary.TryAdd(key, key)),
                2 => Task.Run(() => { }),
                _ => ValueTask.CompletedTask,
            },
            settings: Settings());
    }

    [Theory]
    [InlineData("ConcurrentQueue")]
    [InlineData("ConcurrentStack")]
    [InlineData("ConcurrentBag")]
    [InlineData("locked list")]
    public async Task ForAllParallel_CorrectType_Passes(string type)
    {
        await Property.ForAllParallel(
            () => Create(type),
            Strategy.Integers<int>(-3, 3),
            static (items, value) =>
            {
                if (value > 0)
                {
                    return items.TryAdd(value);
                }

                return value == 0 ? items.ToArray() : items.TryTake(out var taken) ? taken : null;
            },
            settings: Settings());

        static IProducerConsumerCollection<int> Create(string type)
        {
            return type switch
            {
                "ConcurrentQueue" => new ConcurrentQueue<int>(),
                "ConcurrentStack" => new ConcurrentStack<int>(),
                "ConcurrentBag" => new ConcurrentBag<int>(),
                _ => new LockedList(),
            };
        }
    }

    [Fact]
    public async Task ForAllParallel_ExceptionInEveryOrder_IsAnAnswer()
    {
        await Property.ForAllParallel(
            static () => new ConcurrentQueue<int>(),
            Ops,
            static (queue, op) =>
            {
                if (op == Op.Read)
                {
                    return queue.TryDequeue(out var item) ? item : throw new InvalidOperationException("empty");
                }

                queue.Enqueue(1);
                return null;
            },
            settings: Settings());
    }

    [Fact]
    public async Task ForAllParallel_EveryCommandThrows_SaysThatNothingWasTested()
    {
        var ex = await Assert.ThrowsAsync<ConjectureException>(
            () => Property.ForAllParallel<object, Op>(
                static () => new(), Ops, static (_, _) => throw new InvalidOperationException("broken"), settings: Settings()));

        Assert.Contains("broken", ex.Message);
    }

    [Fact]
    public async Task ForAllParallel_RandomAnswers_SaysThatCommandsAreNotRepeatable()
    {
        var ex = await Assert.ThrowsAsync<ConjectureException>(
            () => Property.ForAllParallel(static () => new object(), Ops, static (_, _) => Guid.NewGuid(), settings: Settings()));

        Assert.Contains("one at a time, give different answers", ex.Message);
    }

    [Fact]
    public async Task ForAllParallel_Deadlock_ShowsTheCommandsThatStillRun()
    {
        // Messages are the same in every culture, also in one with a decimal comma.
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("nb-NO");
        var ex = await Assert.ThrowsAsync<ConjectureException>(
            () => Property.ForAllParallel(
                static () => new Rendezvous(),
                Ops,
                static (rendezvous, op) =>
                {
                    rendezvous.Meet(TimeSpan.FromMilliseconds(5));
                    if (rendezvous.HaveMet)
                    {
                        Thread.Sleep(Timeout.Infinite);
                    }

                    return null;
                },
                settings: Settings(TimeSpan.FromMilliseconds(500))));

        Assert.Contains("0.5 seconds", ex.Message);
        Assert.Equal(2, ex.Message.Split("← still running").Length - 1);
    }

    [Fact]
    public async Task ForAllParallel_SystemIsDisposable_DisposesEachOne()
    {
        var created = 0;
        var disposed = 0;

        await Property.ForAllParallel(
            () =>
            {
                Interlocked.Increment(ref created);
                return new Disposable(() => Interlocked.Increment(ref disposed));
            },
            Ops,
            static (_, op) => op,
            settings: Settings());

        Assert.NotEqual(0, created);
        Assert.Equal(created, disposed);
    }

    [Fact]
    public async Task ForAllParallel_CreateThrows_FailsWithThatException()
    {
        var ex = await Assert.ThrowsAsync<PropertyFailedException>(
            () => Property.ForAllParallel<object, Op>(
                static () => throw new InvalidOperationException("no server"), Ops, static (_, op) => op, settings: Settings()));

        Assert.IsType<InvalidOperationException>(ex.InnerException);
        Assert.Equal("no server", ex.InnerException.Message);
    }

    [Fact]
    public async Task ForAllParallel_CancelledDuringTheRun_ThrowsCancellation()
    {
        using CancellationTokenSource cts = new();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => Property.ForAllParallel(
                static () => new object(),
                Ops,
                (_, _) =>
                {
                    cts.Cancel();
                    Thread.Sleep(Timeout.Infinite);
                    return null;
                },
                settings: Settings(),
                cancellationToken: cts.Token));
    }

    [Fact]
    public async Task ForAllParallel_OneStep_Throws()
    {
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(
            () => Property.ForAllParallel(static () => new object(), Ops, static (_, op) => op, maxSteps: 1));
    }

    [Theory]
    [InlineData(new[] { 1, 2 }, new[] { 1, 2 }, true)]
    [InlineData(new[] { 1, 2 }, new[] { 2, 1 }, false)]
    public void Answer_Sequence_ComparesElementsInOrder(int[] left, int[] right, bool equal)
    {
        Assert.Equal(equal, ParallelAnswer.AreEqual(ParallelAnswer.Of(() => left), ParallelAnswer.Of(() => right)));
        Assert.True(ParallelAnswer.AreEqual(ParallelAnswer.Of(() => left.ToHashSet()), ParallelAnswer.Of(() => right.ToHashSet())));
    }

    /// <summary>Waits until both threads are in, so that the test finds its race on a busy machine too.</summary>
    private sealed class Rendezvous
    {
        private int inside;

        internal bool HaveMet { get; private set; }

        internal void Meet(TimeSpan patience)
        {
            Interlocked.Increment(ref inside);
            if (SpinWait.SpinUntil(() => HaveMet || Volatile.Read(ref inside) == 2, patience))
            {
                HaveMet = true;
            }

            Interlocked.Decrement(ref inside);
        }
    }

    private sealed class RacyCounter
    {
        private readonly Rendezvous rendezvous = new();

        internal int Count { get; private set; }

        internal int Add()
        {
            var before = Count;
            rendezvous.Meet(TimeSpan.FromMilliseconds(1));
            Count = before + 1;
            return before;
        }
    }

    private sealed class Disposable(Action dispose) : IDisposable
    {
        public void Dispose()
        {
            dispose();
        }
    }

    private sealed class LockedList : IProducerConsumerCollection<int>
    {
        private readonly List<int> items = [];

        public int Count => items.Count;

        public bool IsSynchronized => true;

        public object SyncRoot => items;

        public bool TryAdd(int item)
        {
            lock (items)
            {
                items.Add(item);
                return true;
            }
        }

        public bool TryTake(out int item)
        {
            lock (items)
            {
                item = items.Count == 0 ? 0 : items[0];
                if (items.Count == 0)
                {
                    return false;
                }

                items.RemoveAt(0);
                return true;
            }
        }

        public int[] ToArray()
        {
            lock (items)
            {
                return [.. items];
            }
        }

        public void CopyTo(int[] array, int index)
        {
            ToArray().CopyTo(array, index);
        }

        public void CopyTo(Array array, int index)
        {
            ToArray().CopyTo(array, index);
        }

        public IEnumerator<int> GetEnumerator()
        {
            return ToArray().AsEnumerable().GetEnumerator();
        }

        System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator()
        {
            return GetEnumerator();
        }
    }
}