// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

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

    private static GrowthResult<int[]>? Find(Action<int[]> method, double limit)
    {
        return new GrowthCheck<int>(Strategy.Integers<int>(), MeterOf(method, limit), seed: 1).FindTooFast();
    }

    private static GrowthMeter<T[]> MeterOf<T>(Action<T[]> method, double limit)
    {
        return new((size, items) => GrowthRun.Prepare<T[]>(size, () => [.. items], method, static () => null), limit);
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