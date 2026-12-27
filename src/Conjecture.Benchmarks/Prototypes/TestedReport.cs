// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Diagnostics;

using Conjecture.Internal;

namespace Conjecture.Benchmarks.Prototypes;

/// <summary>Shows what tests were tested with, and how reliable a wanted share is.</summary>
internal static class TestedReport
{
    internal static async Task Tested()
    {
        // The search is wrong for the last item, and the test passes because x is almost never in the list.
        Delegate search = (List<int> items, int x) =>
        {
            items.Sort();
            Property.Label("x is in the list", items.Contains(x));
            var found = items.Count > 1 && items.Take(items.Count - 1).Contains(x);
            if (found != items.Contains(x) && items.Count > 5)
            {
                throw new InvalidOperationException("Wrong.");
            }
        };
        Delegate parse = (string text, bool strict, DayOfWeek day, double number) => Property.Assume(text.Length < 15);
        TestOutputLogger logger = new(Console.WriteLine);
        foreach (var test in new[] { search, parse })
        {
            await PrototypeReport.RunTest(test, new() { Seed = 1, SaveExamples = false, ShowTested = true, UseTargeting = false, Logger = logger });
        }

        var missed = 0;
        for (var seed = 1UL; seed <= 200; seed++)
        {
            missed += (await PrototypeReport.RunTest(search, new() { Seed = seed, SaveExamples = false })).Result.Passed ? 1 : 0;
        }

        Console.WriteLine($"The wrong search passed in {missed} of 200 runs.");
        Delegate wanted = (List<int> items, int x) => Property.Label("x is in the list", items.Contains(x), atLeast: 0.1);
        try
        {
            await PrototypeReport.RunTest(wanted, new() { Seed = 1, SaveExamples = false });
        }
        catch (ConjectureException ex)
        {
            Console.WriteLine(ex.Message);
        }

        Delegate cheap = (int a, string b) => { };
        foreach (var on in new[] { false, true, false, true })
        {
            var started = Stopwatch.GetTimestamp();
            await PrototypeReport.RunTest(cheap, new() { Seed = 1, SaveExamples = false, ShowTested = on, MaxExamples = 200_000 });
            Console.WriteLine($"200,000 examples, {(on ? "counted" : "not counted")}: {Stopwatch.GetElapsedTime(started).TotalMilliseconds:0} ms");
        }
    }

    internal static async Task Labels()
    {
        const int seeds = 400;
        Console.WriteLine("\nA test wants at least 10%. How often it fails, and how many examples it runs on average (most).");
        Console.WriteLine($"{"real share",-12}{"Plain",18}{"Certain",26}{"WhenBelow",26}");
        foreach (var share in new[] { 0, 2, 5, 8, 9, 10, 11, 12, 15, 20, 30 })
        {
            Console.Write($"{share + "%",-12}");
            foreach (var rule in Enum.GetValues<LabelRule>())
            {
                var failures = 0;
                List<int> runs = [];
                for (var seed = 1UL; seed <= seeds; seed++)
                {
                    var count = 0;
                    SplittableRandom random = new(seed);
                    try
                    {
                        await TestRunner.Run(new() { Seed = seed, SaveExamples = false, LabelRule = rule }, _ =>
                        {
                            count++;
                            Property.Label("rare", random.Below(100) < share, atLeast: 0.1);
                        });
                    }
                    catch (ConjectureException)
                    {
                        failures++;
                    }

                    runs.Add(count);
                }

                Console.Write($"{$"{100.0 * failures / seeds:0.#}%  {runs.Average():0} ({runs.Max()})",22}");
            }

            Console.WriteLine();
        }
    }
}