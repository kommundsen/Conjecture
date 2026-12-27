// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Diagnostics;
using System.Text.RegularExpressions;

using Conjecture.Internal;

namespace Conjecture.Benchmarks.Prototypes;

/// <summary>Checks the search for slow inputs on methods whose growth is known.</summary>
internal static partial class GrowthReport
{
    private static readonly Regex Nested = new("^(a+)+$", RegexOptions.Compiled);
    private static readonly Regex Trailing = new(@"\s+$", RegexOptions.Compiled);
    private static readonly Regex Linear = new("^[a-z]+$", RegexOptions.Compiled);

    private static long sink;
    private static long comparisons;

    private static readonly (string Name, string Expected, Func<ulong, GrowthLine> Run)[] Cases =
    [
        ("sum", "1", OnNumbers(items => sink += items.Sum(i => (long)i))),
        ("LINQ Distinct", "1", OnNumbers(items => sink += items.Distinct().Count())),
        ("Array.Sort", "1, a bit more", OnNumbers(Array.Sort)),
        ("regex ^[a-z]+$", "1", OnText(text => sink += Linear.IsMatch(text) ? 1 : 0)),
        ("Contains in a loop", "2", OnNumbers(Deduplicate)),
        ("text += in a loop", "2", OnText(Concatenate)),
        ("insertion sort", "2", OnNumbers(InsertionSort)),
        ("quicksort, first item", "2, if sorted", OnNumbers(items => QuickSort(items, 0, items.Length - 1))),
        (@"regex \s+$", "1, .NET is smart", OnText(text => sink += Trailing.IsMatch(text) ? 1 : 0)),
        ("regex ^(a+)+$", "explodes, a...a!", OnText(text => sink += Nested.IsMatch(text) ? 1 : 0)),
        ("  hint: its characters", "explodes, a...a!", OnText(text => sink += Nested.IsMatch(text) ? 1 : 0, "^(a+)+$")),
        ("three loops", "3", OnNumbers(ThreeLoops)),
    ];

    private readonly record struct GrowthLine(double Time, double Bytes, bool IsExplosive, string Shape, int Size, TimeSpan TimeAtSize, int Runs, TimeSpan SearchTime);

    internal static Task Growth()
    {
        foreach (var isBusy in new[] { false, true })
        {
            using CancellationTokenSource stop = new();
            Thread[] others = isBusy ? [.. Enumerable.Range(0, Environment.ProcessorCount).Select(_ => new Thread(() => Spin(stop.Token)))] : [];
            Array.ForEach(others, thread => thread.Start());
            var repeats = isBusy ? 6 : 8;
            Console.WriteLine($"\nPower of the growth, {repeats} searches each{(isBusy ? ", while every core is busy" : "")}");
            foreach ((var name, var expected, var run) in Cases)
            {
                List<GrowthLine> lines = [.. Enumerable.Range(1, repeats).Select(seed => run((ulong)seed))];
                var times = lines.Select(l => l.IsExplosive ? double.PositiveInfinity : l.Time).Order().ToList();
                var shape = lines.GroupBy(l => l.Shape).MaxBy(g => g.Count())!.Key;
                Console.WriteLine($"{name,-23} expected {expected,-17} found {Show(times[0])} to {Show(times[^1])} ({times.Count(t => t > 1.5)} of {repeats} above 1.5), bytes {lines.Average(l => l.Bytes):0.0}, "
                    + $"{lines.Average(l => l.Runs):0} runs, {lines.Average(l => l.SearchTime.TotalSeconds):0.0} s, e.g. {lines[0].Size} items in {lines[0].TimeAtSize.TotalMilliseconds:0.0} ms: {shape}");
            }

            stop.Cancel();
            Array.ForEach(others, thread => thread.Join());
        }

        return Task.CompletedTask;

        static string Show(double power)
        {
            return double.IsInfinity(power) ? "explodes" : power.ToString("0.00");
        }

        static void Spin(CancellationToken stop)
        {
            while (!stop.IsCancellationRequested)
            {
                Thread.SpinWait(1000);
            }
        }
    }

    /// <summary>What <see cref="Property.Maximize"/> finds today, for the quicksort that is slow when the items are sorted.</summary>
    internal static async Task Maximize()
    {
        foreach (var byTime in new[] { false, true })
        {
            foreach (var isTargeting in new[] { false, true })
            {
                List<double> shares = [];
                for (var seed = 1UL; seed <= 20; seed++)
                {
                    var most = 0.0;
                    await TestRunner.Run(new() { Seed = seed, SaveExamples = false, MaxExamples = 2000, UseTargeting = isTargeting }, data =>
                    {
                        var items = Strategy.Arrays(Strategy.Integers<int>(), 100, 100).Generate(data);
                        comparisons = 0;
                        var started = Stopwatch.GetTimestamp();
                        QuickSort(items, 0, items.Length - 1);
                        var time = Stopwatch.GetTimestamp() - started;
                        most = Math.Max(most, comparisons);
                        Property.Maximize(byTime ? time : comparisons);
                    });
                    shares.Add(most / (100 * 99 / 2));
                }

                Console.WriteLine($"Quicksort of 100 items, maximize {(byTime ? "time" : "comparisons")}, 2000 examples, targeting {(isTargeting ? "on" : "off")}: reached {shares.Average():P0} of the worst case ({shares.Min():P0} to {shares.Max():P0})");
            }
        }
    }

    private static Func<ulong, GrowthLine> OnNumbers(Action<int[]> method)
    {
        return seed => Run(Strategy.Integers<int>(), method, seed);
    }

    private static Func<ulong, GrowthLine> OnText(Action<string> method, string likely = "")
    {
        return seed => Run(Strategy.Integers<int>(' ', '~').Select(c => (char)c), items => method(new(items)), seed, [.. likely]);
    }

    private static GrowthLine Run<T>(Strategy<T> items, Action<T[]> method, ulong seed, params T[] likely)
    {
        var result = new GrowthCheck<T>(items, method, seed, likely).Run();
        return new(result.TimePower, result.BytePower, result.IsExplosive, result.Shape.Name, result.Size, result.TimeAtSize, result.Runs, result.SearchTime);
    }

    private static void Deduplicate(int[] items)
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

    private static void Concatenate(string text)
    {
        var result = "";
        foreach (var c in text)
        {
            result += c;
        }

        sink += result.Length;
    }

    private static void InsertionSort(int[] items)
    {
        for (var i = 1; i < items.Length; i++)
        {
            for (var j = i; j > 0 && items[j - 1] > items[j]; j--)
            {
                (items[j - 1], items[j]) = (items[j], items[j - 1]);
            }
        }
    }

    private static void QuickSort(int[] items, int first, int last)
    {
        if (first >= last)
        {
            return;
        }

        var pivot = items[first];
        var middle = first;
        for (var i = first + 1; i <= last; i++)
        {
            comparisons++;
            if (items[i] < pivot)
            {
                middle++;
                (items[middle], items[i]) = (items[i], items[middle]);
            }
        }

        (items[first], items[middle]) = (items[middle], items[first]);
        QuickSort(items, first, middle - 1);
        QuickSort(items, middle + 1, last);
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
}