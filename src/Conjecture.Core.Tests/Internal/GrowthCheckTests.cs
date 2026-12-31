// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;

using Conjecture.Internal;

namespace Conjecture.Core.Tests.Internal;

public class GrowthCheckTests
{
    private const double Linear = 1.5;
    private const double Quadratic = 2.5;

    private static long sink;

    [Fact]
    public void ThreadClock_DoesNotCountWaiting()
    {
        var started = ThreadClock.Nanoseconds;
        Thread.Sleep(100);

        Assert.True(ThreadClock.IsPrecise);
        Assert.InRange(ThreadClock.Nanoseconds - started, 0, 50_000_000);
    }

    [Fact]
    public void Sort_IsFastEnough()
    {
        Assert.Null(Find(Array.Sort, Linear));
    }

    [Fact]
    public void StringSet_IsFastEnough()
    {
        Assert.Null(Find(items => sink += items.Select(i => i.ToString()).ToHashSet().Count, Linear));
    }

    [Fact]
    public void SearchInALoop_IsTooFast_ForLinear()
    {
        var result = Find(CountUnique, Linear);

        Assert.NotNull(result);
        Assert.InRange(result.Power, Linear, Quadratic);
    }

    [Fact]
    public void SearchInALoop_BehindMoreWorkForEachItem_IsTooFast_ForLinear()
    {
        var result = Find(items =>
        {
            List<string> unique = [];
            foreach (var item in items)
            {
                var name = string.Join('-', Enumerable.Range(0, 8).Select(i => (item + i).ToString("D11").Normalize().ToUpperInvariant()));
                if (!unique.Contains(name))
                {
                    unique.Add(name);
                }
            }

            sink += unique.Count;
        }, Linear);

        Assert.NotNull(result);
    }

    [Fact]
    public void SearchInALoop_IsFine_ForQuadratic()
    {
        Assert.Null(Find(CountUnique, Quadratic));
    }

    [Fact]
    public void ThreeLoops_AreTooFast_ForQuadratic()
    {
        Assert.NotNull(Find(ThreeLoops, Quadratic));
    }

    [Fact]
    public void Quicksort_OnTheFirstItem_NeedsSortedItems()
    {
        var result = Find(items => QuickSort(items, 0, items.Length - 1), Linear);

        Assert.NotNull(result);
        Assert.Contains("sorted", result.Shape.Description);
    }

    [Fact]
    public void NestedRepeats_InARegex_Explode()
    {
        Regex regex = new("^(a+)+$", RegexOptions.Compiled);
        var characters = Strategy.ElementOf(['a', 'b', '!']);
        GrowthCheck<char> check = new(characters, MeterOf<char>(text => sink += regex.IsMatch(new(text)) ? 1 : 0, Quadratic), seed: 1);

        Assert.True(check.FindTooFast()?.IsExplosive);
    }

    // A busy machine needs all the time to choose which inputs to measure. The slowest ones were then never measured. With seed 17, the
    // quick looks had no slow input, because some were the same.
    [Theory]
    [InlineData(1)]
    [InlineData(17)]
    public void ExponentialRegex_IsFoundWhenTheTimeIsUp(ulong seed)
    {
        System.Text.RegularExpressions.Regex regex = new("^(a+)+$");
        GrowthCheck<char> check = new(Strategy.ElementOf(['a', 'b', '!']), MeterOf<char>(text => sink += regex.IsMatch(new(text)) ? 1 : 0, Quadratic), seed)
        {
            LongestSearch = TimeSpan.Zero,
        };

        Assert.True(check.FindTooFast()?.IsExplosive);
    }

    // Random items of one size can happen to have more costly ones than those of the size before.
    [Fact]
    public void JumpBetweenSmallSizes_IsNotExponential()
    {
        GrowthMeter<int> meter = new((size, _) => () => Work(size + (size < 30 ? 0 : size < 32 ? 150 : 400)), Linear);

        Assert.Null(meter.MeasureTooFast(new("a jump", static size => size), TestContext.Current.CancellationToken));

        static void Work(int units)
        {
            for (var i = 0; i < units * 200; i++)
            {
                sink += i;
            }
        }
    }

    // A busy machine can hold up the first runs, which look slow then. The search ended there, or saw no jump in time after them.
    [Theory]
    [InlineData(12)]
    [InlineData(14)]
    [InlineData(16)]
    public void ExponentialMethodThatIsHeldUpOnce_IsFound(int heldUpSize)
    {
        var token = TestContext.Current.CancellationToken;

        Assert.Equal(double.PositiveInfinity, Meter(1).Screen(new("held up", static size => size), token));
        Assert.True(Meter(3).MeasureTooFast(new("held up", static size => size), token)?.IsExplosive);

        GrowthMeter<int> Meter(int heldUpRuns)
        {
            return new((size, _) => () => Work(((1L << size) * 10) + (size == heldUpSize && heldUpRuns-- > 0 ? 60_000_000 : 0)), Quadratic);
        }
    }

    // The speed of a busy machine changes. When it was slower at one size, the next one didn't seem to take much longer.
    [Fact]
    public void ExponentialMethodWithOneFlatStep_IsFound()
    {
        GrowthMeter<int> meter = new((size, _) => () => Work((1L << size) * (size == 14 ? 220 : 100)), Quadratic);

        Assert.True(meter.MeasureTooFast(new("a flat step", static size => size), TestContext.Current.CancellationToken)?.IsExplosive);
    }

    // Three items in 26 cost far more than the others, and an input with fewer than 14 items has none. So 14 items take a thousand times as
    // long as 12, although each item always costs the same.
    [Theory]
    [InlineData(100_000)]
    [InlineData(30_000_000)]
    public void FewItemsThatCostMuchMore_AreFine(int cost)
    {
        var meter = MeterOf<int>(items => Array.ForEach(items, item => Work(item % 26 is 13 or 14 or 15 ? cost : 20)), Linear);

        Assert.Null(meter.MeasureTooFast(new("a few costly items", static size => [.. Enumerable.Range(0, size)]), TestContext.Current.CancellationToken));
    }

    [Fact]
    public void Split_KeepsEachItemOnce()
    {
        var pieces = GrowthCheck<int>.Split([.. Enumerable.Range(0, 10)], 3).ToList();

        Assert.Equal(Enumerable.Range(0, 10), pieces.SelectMany(piece => piece.Piece));
        Assert.All(pieces, piece => Assert.InRange(piece.Size, 3, 4));
        Assert.All(pieces, piece => Assert.Equal(piece.Size, piece.Piece.Length));
    }

    // As a processor with a cache that holds 65,536 items does, but no more: each item takes longer once, and then the time is linear.
    [Fact]
    public void JumpWhereTheCacheEnds_IsNotTooFast()
    {
        GrowthMeter<int> meter = new((size, _) => () => Work((long)size * CostOfItem(size)), Linear);

        Assert.Null(meter.MeasureTooFast(new("a jump", static size => size), TestContext.Current.CancellationToken));

        static int CostOfItem(int size)
        {
            return size switch
            {
                < 32_768 => 1,
                <= 65_536 => 16,
                _ => 64,
            };
        }
    }

    // Each item takes so little time that a slow memory could be the reason, so larger inputs must show that it goes on.
    // The meter only does a second step when the first took less than 250 ms, so this leaves room for a computer that is ten times slower.
    [Fact]
    public void SlowMethodWithQuickSteps_IsTooFast()
    {
        GrowthMeter<int> meter = new((size, _) => () => Work((long)size * size / 4_000), Linear);

        var result = meter.MeasureTooFast(new("quick steps", static size => size), TestContext.Current.CancellationToken);

        Assert.NotNull(result);
        Assert.Equal(16, result.Points[^1].Size / result.Points[^3].Size);
        Assert.InRange(GrowthResult<int>.PowerBetween(result.Points[^2], result.Points[^1]), 1.8, 2.2);
    }

    // Each unit takes equally long from the first call on. .NET optimizes other methods while they run, so small inputs seem slow at first.
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    private static void Work(long units)
    {
        var value = 1UL;
        for (var i = 0L; i < units; i++)
        {
            value = (value * 6_364_136_223_846_793_005) + 1_442_695_040_888_963_407;
        }

        sink += (long)value;
    }

    private static GrowthResult<int[]>? Find(Action<int[]> method, double limit)
    {
        return new GrowthCheck<int>(Strategy.Integers<int>(), MeterOf(method, limit), seed: 1).FindTooFast();
    }

    private static GrowthMeter<T[]> MeterOf<T>(Action<T[]> method, double limit)
    {
        return new((size, items) => GrowthRun.Prepare<T[]>(size, () => [.. items], method, static () => null), limit) { Split = GrowthCheck<T>.Split };
    }

    private static void CountUnique(int[] items)
    {
        List<int> unique = [];
        foreach (var item in items)
        {
            if (!unique.Contains(item))
            {
                unique.Add(item);
            }
        }

        sink += unique.Count;
    }

    private static void ThreeLoops(int[] items)
    {
        foreach (var a in items)
        {
            foreach (var b in items)
            {
                foreach (var c in items)
                {
                    sink += a ^ b ^ c;
                }
            }
        }
    }

    // Keeps equal items together. The strategy repeats some numbers, which would make random items slow too.
    private static void QuickSort(int[] items, int first, int last)
    {
        if (first >= last)
        {
            return;
        }

        var pivot = items[first];
        var start = first;
        var end = last;
        for (var i = first + 1; i <= end;)
        {
            if (items[i] < pivot)
            {
                (items[start], items[i]) = (items[i], items[start]);
                start++;
                i++;
            }
            else if (items[i] > pivot)
            {
                (items[end], items[i]) = (items[i], items[end]);
                end--;
            }
            else
            {
                i++;
            }
        }

        QuickSort(items, first, start - 1);
        QuickSort(items, end + 1, last);
    }
}