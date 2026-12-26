// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Numerics;

using Conjecture;
using Conjecture.Internal;

namespace Conjecture.Core.Tests.Strategies;

public class EdgeCaseTests
{
    private const int Examples = 500;

    private static void AssertFinds<T>(Strategy<T> strategy, params T[] expected)
    {
        IReadOnlyList<T> samples = strategy.WithSeed(1UL).Sample(Examples);
        Assert.All(expected, value => Assert.Contains(value, samples));
    }

    private static void AssertFinds<T>(Strategy<T> strategy, Func<T, bool> predicate)
    {
        Assert.Contains(strategy.WithSeed(1UL).Sample(Examples), value => predicate(value));
    }

    [Fact]
    public void Integers_FindLimitsAndNumbersAroundZero()
    {
        AssertFinds(Strategy.Integers<int>(), 0, 1, -1, int.MinValue, int.MinValue + 1, int.MaxValue, int.MaxValue - 1);
        AssertFinds(Strategy.Integers<ulong>(), 0UL, 1UL, ulong.MaxValue);
        AssertFinds<Int128>(Strategy.Integers<Int128>(), 0, Int128.MinValue, Int128.MaxValue);
        AssertFinds<UInt128>(Strategy.Integers<UInt128>(), 0, UInt128.MaxValue);
    }

    [Fact]
    public void Integers_LimitsOnBothSidesOfZero_CoverTheWholeRange()
    {
        var samples = Strategy.Integers(-1, 1000).WithSeed(1UL).Sample(Examples);

        Assert.All(samples, value => Assert.InRange(value, -1, 1000));
        Assert.Contains(-1, samples);
        Assert.Contains(1000, samples);
        Assert.InRange(samples.Count(value => value is > 500 and < 999), Examples / 10, Examples);
    }

    [Theory]
    [InlineData(-1, 6)]
    [InlineData(-6, 1)]
    [InlineData(3, 10)]
    [InlineData(-10, -3)]
    [InlineData(0, 7)]
    public void Integers_SmallRange_GiveEveryValueAboutAsOften(int min, int max)
    {
        var samples = Strategy.Integers(min, max).WithSeed(1UL).Sample(8000);

        Assert.All(samples, value => Assert.InRange(value, min, max));
        Assert.All(Enumerable.Range(min, 8), value => Assert.InRange(samples.Count(sample => sample == value), 800, 1200));
    }

    [Fact]
    public void BigIntegers_FindLimitsAndZero()
    {
        var limit = BigInteger.Pow(10, 40);
        AssertFinds(Strategy.Integers(-limit, limit), 0, 1, -limit, limit);
    }

    [Fact]
    public void Doubles_FindSpecialValues()
    {
        AssertFinds(
            Strategy.Doubles(),
            0.0, 1.0, double.NaN, double.PositiveInfinity, double.NegativeInfinity, double.MaxValue, double.MinValue, double.Epsilon);
        AssertFinds(Strategy.Doubles(), value => value == 0 && double.IsNegative(value));
        AssertFinds(Strategy.Doubles(), value => value == Math.Floor(value) && Math.Abs(value) is > 1 and < 1000);
        AssertFinds(Strategy.Doubles(-1, 3), -1.0, 0.0, 3.0);
    }

    [Fact]
    public void Doubles_LimitsFurtherApartThanDoubleCanHold_AreFinite()
    {
        Assert.All(
            Strategy.Doubles(double.MinValue, double.MaxValue).WithSeed(1UL).Sample(Examples),
            value => Assert.True(double.IsFinite(value)));
    }

    [Fact]
    public void Decimals_FindLimitsAndZero()
    {
        AssertFinds(Strategy.Decimals(), 0m, decimal.MinValue, decimal.MaxValue);
        AssertFinds(Strategy.Decimals(-5m, 100m), -5m, 0m, 100m);
        Assert.All(Strategy.Decimals(0.5m, 0.75m).WithSeed(1UL).Sample(Examples), value => Assert.InRange(value, 0.5m, 0.75m));
    }

    [Fact]
    public void Dates_FindLimitsMidnightAndLeapDays()
    {
        AssertFinds(Strategy.DateTimes(), value => value.Ticks == 0);
        AssertFinds(Strategy.DateTimes(), value => value.Ticks == DateTime.MaxValue.Ticks);
        AssertFinds(Strategy.DateTimes(), value => value.Date > DateTime.MinValue && value.TimeOfDay == TimeSpan.Zero);
        AssertFinds(Strategy.DateTimes(), value => value is { Month: 2, Day: 29 });
        AssertFinds(Strategy.DateTimeOffsets(), DateTimeOffset.MinValue, DateTimeOffset.MaxValue);
        AssertFinds(Strategy.DateOnlyValues(), DateOnly.MinValue, DateOnly.MaxValue);
        AssertFinds(Strategy.DateOnlyValues(), value => value is { Month: 2, Day: 29 });
    }

    [Fact]
    public void Dates_StayWithinLimits()
    {
        DateTime min = new(2024, 2, 28, 13, 0, 0);
        DateTime max = new(2024, 3, 1, 1, 0, 0);

        Assert.All(Strategy.DateTimes(min, max).WithSeed(1UL).Sample(Examples), value => Assert.InRange(value, min, max));
    }

    [Fact]
    public void Times_FindLimitsAndZero()
    {
        AssertFinds(Strategy.TimeOnlyValues(), TimeOnly.MinValue, TimeOnly.MaxValue, new TimeOnly(12, 0));
        AssertFinds(Strategy.TimeSpans(), TimeSpan.Zero, TimeSpan.MinValue, TimeSpan.MaxValue);
    }

    [Fact]
    public void Lists_FindSizesAndRepeatedElements()
    {
        var lists = Strategy.Lists(Strategy.Integers<int>());

        AssertFinds(lists, list => list.Count == 0);
        AssertFinds(lists, list => list.Count == 1);
        AssertFinds(lists, list => list.Count == 100);
        AssertFinds(lists, list => list.Where(value => Math.Abs((long)value) > 10_000 && value is > int.MinValue + 2 and < int.MaxValue - 2)
            .GroupBy(value => value).Any(group => group.Count() > 1));
    }

    [Fact]
    public void Strings_FindBlankAndRepeatedCharacters()
    {
        AssertFinds(Strategy.Strings(), "");
        AssertFinds(Strategy.Strings(), value => value.Length > 0 && string.IsNullOrWhiteSpace(value));
        AssertFinds(Strategy.Strings(), value => value.Length > 2 && value.Distinct().Count() == 1);
    }

    [Fact]
    public void Strings_WithAllCharacters_FindSpecialOnes()
    {
        var strings = Strategy.Strings(minCodepoint: 0, maxCodepoint: 0x10FFFF);

        AssertFinds(strings, value => value.Contains('\0'));
        AssertFinds(strings, value => value.Contains('\n'));
        AssertFinds(strings, value => value.Any(char.IsAsciiLetter));
        AssertFinds(strings, value => value.EnumerateRunes().Any(rune => !rune.IsBmp));
    }

    [Fact]
    public void Sets_FewerDistinctValuesThanTheSize_KeepWhatWasFound()
    {
        var set = Strategy.Sets(Strategy.Booleans(), minSize: 1).WithSeed(1UL).Sample(50);
        var dictionary = Strategy.Dictionaries(Strategy.Booleans(), Strategy.Integers<int>(), minSize: 1).WithSeed(1UL).Sample(50);

        Assert.All(set, value => Assert.InRange(value.Count, 1, 2));
        Assert.All(dictionary, value => Assert.InRange(value.Count, 1, 2));
    }

    [Fact]
    public void Replay_GivesTheSameValue()
    {
        var strategy = Strategy.Tuples(
            Strategy.Lists(Strategy.Integers<int>()),
            Strategy.Strings(minCodepoint: 0, maxCodepoint: 0x10FFFF),
            Strategy.Decimals(-5m, 100m),
            Strategy.DateTimes());

        for (var seed = 0UL; seed < 200; seed++)
        {
            var generated = ConjectureData.ForGeneration(new SplittableRandom(seed));
            var value = strategy.Generate(generated);
            var replayed = strategy.Generate(ConjectureData.ForRecord(generated.IRNodes));

            Assert.Equal(value.Item1, replayed.Item1);
            Assert.Equal(value.Item2, replayed.Item2);
            Assert.Equal(value.Item3, replayed.Item3);
            Assert.Equal(value.Item4, replayed.Item4);
        }
    }

    [Fact]
    public async Task ShrinkingTheLargestNumber_Ends()
    {
        var failure = await Assert.ThrowsAsync<PropertyFailedException>(() => Property.ForAll(
            Strategy.Integers<ulong>(),
            value => value != ulong.MaxValue,
            new ConjectureSettings { Seed = 1UL, UseDatabase = false, MaxExamples = 1000 }));

        Assert.DoesNotContain("one minute", failure.Message);
    }
}