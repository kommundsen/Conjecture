// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

namespace Conjecture.Core.Tests.EndToEnd;

/// <summary>Bugs that need two values to be equal or close to each other, or a text with something that the code looks for.</summary>
public class RelatedValuesE2ETests
{
    private static readonly Strategy<DateOnly> Days = Strategy.DateOnlyValues(new(2020, 1, 1), new(2030, 12, 31));
    private static readonly Strategy<int> Nights = Strategy.Integers(1, 30);
    private static readonly Strategy<DateTime> Times = Strategy.DateTimes(new(2020, 1, 1), new(2030, 1, 1));

    [Fact]
    public async Task PeriodInsideAnother_IsFoundAndShrinks()
    {
        var bookings = Strategy.Tuples(Days, Nights, Days, Nights);

        await AssertFinds(
            bookings,
            static b => !(b.Item3 > b.Item1 && b.Item3.AddDays(b.Item4) < b.Item1.AddDays(b.Item2)),
            atLeast: 14,
            (new DateOnly(2020, 1, 1), 3, new DateOnly(2020, 1, 2), 1));
    }

    [Fact]
    public async Task PeriodThatStartsWhereAnotherEnds_IsFoundAndShrinks()
    {
        await AssertFinds(
            Tuples(Days, Nights),
            static b => b.Item1.AddDays(b.Item2) != b.Item3,
            atLeast: 17,
            (new DateOnly(2020, 1, 1), 1, new DateOnly(2020, 1, 2), 1));
        await AssertFinds(
            Tuples(Times, Strategy.TimeSpans(TimeSpan.FromMinutes(1), TimeSpan.FromHours(12))),
            static b => b.Item1 + b.Item2 != b.Item3,
            atLeast: 16,
            (new DateTime(2020, 1, 1), TimeSpan.FromMinutes(1), new DateTime(2020, 1, 1, 0, 1, 0), TimeSpan.FromMinutes(1)));
        await AssertFinds(
            Tuples(Times, Strategy.Integers(15, 480)),
            static b => b.Item1.AddMinutes(b.Item2) != b.Item3,
            atLeast: 9,
            (new DateTime(2020, 1, 1), 15, new DateTime(2020, 1, 1, 0, 15, 0), 15));
        await AssertFinds(
            Tuples(Strategy.Integers(0, 1_000_000), Strategy.Integers(1, 1000)),
            static b => b.Item1 + b.Item2 != b.Item3,
            atLeast: 15,
            (0, 1, 1, 1));
    }

    [Fact]
    public async Task PeriodThatStartsWhereAnotherEnds_IsFoundWhenTheEndIsDrawn()
    {
        var periods = Times.SelectMany(static start => Strategy.DateTimes(start, start.AddDays(7)).Select(end => (Start: start, End: end)));

        await AssertFinds(Pairs(periods), static p => p.Item1.Start == p.Item1.End || p.Item1.End != p.Item2.Start, atLeast: 16);
    }

    [Fact]
    public async Task EqualOrCloseValues_AreFound()
    {
        await AssertFinds(Pairs(Strategy.Integers<int>()), static p => p.Item1 != p.Item2 || p.Item1 == 0, atLeast: 19);
        await AssertFinds(Pairs(Strategy.Integers<long>()), static p => p.Item1 == p.Item2 || Math.Abs((double)p.Item1 - p.Item2) > 60 || p.Item1 is > -1000 and < 1000, atLeast: 16);
        await AssertFinds(Pairs(Strategy.Decimals(0m, 10_000m)), static p => p.Item1 != p.Item2 || p.Item1 == 0, atLeast: 19);
        await AssertFinds(Pairs(Strategy.Decimals(-10_000m, 10_000m)), static p => p.Item1 != p.Item2 || p.Item1 >= 0, atLeast: 16);
        await AssertFinds(Pairs(Strategy.Doubles(0, 1e6)), static p => p.Item1 != p.Item2 || p.Item1 == 0, atLeast: 19);
        await AssertFinds(Pairs(Strategy.Floats()), static p => p.Item1 != p.Item2 || p.Item1 == 0, atLeast: 19);
        await AssertFinds(Pairs(Days), static p => p.Item1 != p.Item2, atLeast: 19);
        await AssertFinds(
            Pairs(Strategy.DateTimes(new(2020, 1, 1), new(2030, 1, 1))), static p => p.Item1 == p.Item2 || p.Item1.Date != p.Item2.Date, atLeast: 19);
        await AssertFinds(
            Pairs(Strategy.TimeSpans(TimeSpan.FromDays(-900), TimeSpan.FromDays(900))),
            static p => p.Item1 == p.Item2 || (p.Item1 - p.Item2).Duration() > TimeSpan.FromMinutes(1) || p.Item1.Duration() < TimeSpan.FromDays(1),
            atLeast: 16);
    }

    [Fact]
    public async Task RelatedTexts_AreFoundAndShrink()
    {
        var texts = Pairs(Strategy.Strings());

        await AssertFinds(texts, static p => p.Item1 != p.Item2 || p.Item1.Length < 3, atLeast: 18, ("   ", "   "));
        await AssertFinds(
            texts,
            static p => p.Item1 == p.Item2 || !p.Item1.Equals(p.Item2, StringComparison.OrdinalIgnoreCase) || !p.Item1.All(char.IsAscii),
            atLeast: 14,
            ("A", "a"),
            ("a", "A"));
        await AssertFinds(
            texts, static p => p.Item2.Length < 2 || p.Item1 == p.Item2 || !p.Item1.StartsWith(p.Item2, StringComparison.Ordinal), atLeast: 14, ("   ", "  "));
    }

    [Fact]
    public async Task TextsInTheCode_AreTriedBetweenOthers()
    {
        Assert.InRange(await CountFinds(Strategy.Strings(), static text => !HasTwoBold(text)), 18, 20);
        Assert.InRange(await CountFinds(Strategy.Strings(), static text => !HasTag(text)), 18, 20);
        Assert.InRange(await CountFinds(Strategy.Strings(maxCodePoint: 0xFF), static text => !HasTag(text)), 18, 20);
    }

    [Fact]
    public async Task RelatedValues_StayInTheLimits()
    {
        var pairs = Strategy.Tuples(Pairs(Strategy.Integers(-20, 1000)), Pairs(Strategy.Decimals(-1.5m, 7m)), Pairs(Strategy.Doubles(-1, 1)), Pairs(Strategy.Strings(2, 5)));

        await Property.ForAll(
            pairs,
            static p => IsBetween(p.Item1, -20, 1000) && IsBetween(p.Item2, -1.5m, 7m) && IsBetween(p.Item3, -1, 1)
                && p.Item4.Item1.Length is >= 2 and <= 5 && p.Item4.Item2.Length is >= 2 and <= 5,
            new() { Seed = 1, MaxExamples = 5000, SaveExamples = false },
            TestContext.Current.CancellationToken);

        static bool IsBetween<T>((T First, T Second) pair, T min, T max)
            where T : IComparable<T>
        {
            return pair.First.CompareTo(min) >= 0 && pair.First.CompareTo(max) <= 0 && pair.Second.CompareTo(min) >= 0 && pair.Second.CompareTo(max) <= 0;
        }
    }

    private static Strategy<(T, T)> Pairs<T>(Strategy<T> strategy)
    {
        return Strategy.Tuples(strategy, strategy);
    }

    /// <summary>Two periods, each with a start and a length.</summary>
    private static Strategy<(TStart, TLength, TStart, TLength)> Tuples<TStart, TLength>(Strategy<TStart> starts, Strategy<TLength> lengths)
    {
        return Strategy.Tuples(starts, lengths, starts, lengths);
    }

    /// <summary>Checks how many of 20 seeds find the bug, and what it shrinks to.</summary>
    private static async Task AssertFinds<T>(Strategy<T> strategy, Func<T, bool> property, int atLeast, params T[] expected)
    {
        var last = default(T);
        var found = await CountFinds(
            strategy,
            value =>
            {
                var passes = property(value);
                last = passes ? last : value;
                return passes;
            },
            seed => Assert.True(expected.Length == 0 || expected.Contains(last), $"Seed {seed} shrank to {last}."));

        Assert.InRange(found, atLeast, 20);
    }

    /// <summary>Runs 100 examples with each of 20 seeds, and counts the seeds that find the bug.</summary>
    private static async Task<int> CountFinds<T>(Strategy<T> strategy, Func<T, bool> property, Action<ulong>? check = null)
    {
        var found = 0;
        for (var seed = 1UL; seed <= 20; seed++)
        {
            ConjectureSettings settings = new() { Seed = seed, MaxExamples = 100, SaveExamples = false, ExplainFailures = false };
            if (await Record.ExceptionAsync(() => Property.ForAll(strategy, property, settings, TestContext.Current.CancellationToken)) is { } failure)
            {
                Assert.IsType<PropertyFailedException>(failure);
                found++;
                check?.Invoke(seed);
            }
        }

        return found;
    }

    private static bool HasTwoBold(string text)
    {
        var first = text.IndexOf("**", StringComparison.Ordinal);
        return first >= 0 && text.IndexOf("**", first + 2, StringComparison.Ordinal) >= 0;
    }

    private static bool HasTag(string text)
    {
        var start = text.IndexOf('<');
        return start >= 0 && text.IndexOf('>', start) > start;
    }
}