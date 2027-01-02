// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Globalization;
using System.Numerics;

using Conjecture.Internal;

using Microsoft.Extensions.Logging;

namespace Conjecture.Core.Tests.Internal;

public class ExampleTallyTests
{
    public static TheoryData<object?, string> Kinds { get; } = new()
    {
        { null, "null" },
        { true, "true" },
        { DayOfWeek.Friday, "Friday" },
        { "", "empty" },
        { "a", "1 character" },
        { "abc", "2 to 5 characters" },
        { "abcdef", "more" },
        { new List<int> { 1 }, "1 item" },
        { new HashSet<int> { 1, 2 }, "2 to 5 items" },
        { new Dictionary<int, int>(), "empty" },
        { -1001, "below -1000" },
        { (sbyte)-1, "-1000 to -1" },
        { 0UL, "0" },
        { 1000L, "1 to 1000" },
        { new BigInteger(1001), "above 1000" },
        { Int128.MinValue, "below -1000" },
        { -0.5, "-1000 to 0" },
        { -0.0, "0" },
        { 0.5m, "0 to 1000" },
        { float.NaN, "NaN or infinite" },
        { double.NegativeInfinity, "NaN or infinite" },
        { Guid.Empty, "other" },
        { new BrokenCollection(), "other" },
    };

    [Theory]
    [MemberData(nameof(Kinds))]
    public void ValueKind_NamesTheKind(object? value, string expected)
    {
        Assert.Equal(expected, ValueKind.Of(value).Name);
    }

    [Fact]
    public async Task PassingRun_LogsTheKindsOfEachArgument()
    {
        var lines = await LinesOf(static (List<int> items, bool flag, Guid id) => { });

        Assert.Contains("Tested 100 examples.", lines);
        Assert.Contains(lines, static line => line.StartsWith("  items: empty ", StringComparison.Ordinal) && line.Contains("%, more "));
        Assert.Contains(lines, static line => line.StartsWith("  flag: false ", StringComparison.Ordinal) && line.Contains("%, true "));
        Assert.DoesNotContain(lines, static line => line.Contains("id:"));
    }

    [Fact]
    public void Describe_RecordAndTuple_ListsTheirParts()
    {
        var text = Describe(
            new Shipment(new("Oslo", 1), new(2026, 3, 1), 5),
            new Shipment(new("Bergen", 2), new(2026, 1, 1), 7),
            new Shipment(null, null, 7));

        Assert.Equal(
            [
                "Tested 3 examples.",
                "  value.To: null 33%, other 67%",
                "  value.Day: null 33%, 2026-01-01 to 2026-03-01 67%",
                "  value.Weight: 5 to 7",
                "  value.To.City: 2 to 5 characters 50%, more 50%",
                "  value.To.Floor: 1 to 2",
            ],
            text.OrderBy(static line => line.Contains("To.")));
        Assert.Contains("  value.Item2: 1 to 2", Describe((true, 1), (true, 2)));
    }

    [Fact]
    public void Describe_ManyParts_ShowsTheFirstOnesOfEachArgument()
    {
        ExampleTally tally = new(TimeSpan.Zero);
        var data = ConjectureData.ForGeneration(new SplittableRandom(1), notesArguments: true);
        data.EndArgument("first", (new Address("Oslo", 1), 2, 3, 4, 5, 6));
        data.EndArgument("second", 1);
        tally.Add(data);

        Assert.Equal(
            [
                "Tested 1 example.",
                "  first.Item2: 2 100%",
                "  first.Item3: 3 100%",
                "  first.Item4: 4 100%",
                "  first.Item5: 5 100%",
                "  first.Item6: 6 100%",
                "  second: 1 100%",
                "  and 2 more values",
            ],
            tally.Describe(0).Split(Environment.NewLine));
    }

    [Theory]
    [InlineData(new[] { 0, 1, 9, 4 }, "0 25%, 1 to 9 75%")]
    [InlineData(new[] { 0, 7 }, "0 50%, 7 50%")]
    [InlineData(new[] { -9, -2, 5000 }, "-9 to -2 67%, above 1000 33%")]
    [InlineData(new[] { 3, 3 }, "3 100%")]
    public void Describe_NumbersOfSeveralKinds_ShowsTheRangeThatCameUp(int[] values, string expected)
    {
        Assert.Contains($"  value: {expected}", Describe([.. values.Cast<object>()]));
    }

    [Fact]
    public void Describe_Fractions_ShowsAShortRange()
    {
        Assert.Contains("  value: 0 33%, 0.1235 to 9.5 67%", Describe(0.0, 0.123456789, 9.5));
    }

    [Fact]
    public void Describe_Property_RunsNoCode()
    {
        Assert.Equal(["Tested 1 example.", "  value.Weight: 1 100%"], Describe(new Calculated(1)));
    }

    [Fact]
    public void Describe_Dates_ShowsTheFirstAndTheLast()
    {
        Assert.Contains("  value: 2026-01-01 to 2026-12-31", Describe(new DateOnly(2026, 12, 31), new DateOnly(2026, 1, 1), new DateOnly(2026, 5, 5)));
        Assert.Contains("  value: 2026-01-01T00:00:00", Describe(new DateTime(2026, 1, 1)));
        Assert.Contains("  value: -01:00:00 to 1.00:00:00", Describe(TimeSpan.FromDays(1), TimeSpan.FromHours(-1)));
    }

    private static string[] Describe(params object?[] values)
    {
        ExampleTally tally = new(TimeSpan.Zero);
        foreach (var value in values)
        {
            var data = ConjectureData.ForGeneration(new SplittableRandom(1), notesArguments: true);
            data.EndArgument("value", value);
            tally.Add(data);
        }

        return tally.Describe(0).Split(Environment.NewLine);
    }

    private sealed record Address(string City, int Floor);

    private sealed record Shipment(Address? To, DateOnly? Day, int Weight);

    private sealed record Calculated(int Weight)
    {
        public int Broken => throw new InvalidOperationException();
    }

    [Fact]
    public async Task PassingRun_LogsTheRangeOfNumbersOfOneKind()
    {
        var lines = await LinesOf(static ([StrategyRange(18, 20)] int age) => { });

        Assert.Contains("  age: 18 to 20", lines);
    }

    [Theory]
    [InlineData(new[] { "abcdefgh", "abcdef", "abcdefg" }, "6 to 8 characters")]
    [InlineData(new[] { "abcdefgh", "ijklmnop" }, "8 characters")]
    [InlineData(new[] { "a", "b" }, "1 character 100%")]
    [InlineData(new[] { "", "" }, "empty 100%")]
    public void Describe_SizesOfOneKind_NamesTheRange(string[] values, string expected)
    {
        ArgumentTally tally = new("text");
        foreach (var value in values)
        {
            tally.Add(ValueKind.Of(value));
        }

        Assert.Equal(expected, tally.Describe());
    }

    [Fact]
    public async Task PassingRun_LogsWhatTheTestGot_NotWhatItLeft()
    {
        var lines = await LinesOf(static (List<int> items) => items.Clear());

        Assert.DoesNotContain(lines, static line => line.Contains("empty 100%"));
    }

    [Fact]
    public async Task PassingRun_LogsTupleItemsWithTheirNames()
    {
        var lines = await LinesOf(static ((int Count, (bool IsPaid, int) Order) pair) => { });

        Assert.Equal(["pair.Count", "pair.Order.IsPaid", "pair.Order.Item2"], NamesIn(lines));
    }

    // The names of this one are in an attribute on the property.
    [Fact]
    public async Task ForAll_LogsTupleItemsWithTheirNames()
    {
        List<string> lines = [];
        var strategy = Strategy.Compose(static ctx => new Parcel(ctx.Generate(Strategy.Tuples(Strategy.Integers(1, 9), Strategy.Integers(1, 9)))));
        await Property.ForAll(strategy, static _ => { }, new() { Logger = LoggerTo(lines) });
        Assert.Equal(["value.Size.Width", "value.Size.Height"], NamesIn(lines));

        lines.Clear();
        await Property.ForAll(strategy.Select(static p => p.Size), static size => { }, new() { Logger = LoggerTo(lines) });
        Assert.Equal(["value.Width", "value.Height"], NamesIn(lines));
    }

    private static IEnumerable<string> NamesIn(IEnumerable<string> lines)
    {
        return lines.SelectMany(static text => text.Split(Environment.NewLine)).Where(static line => line.StartsWith("  ", StringComparison.Ordinal)).Select(static line => line.Trim().Split(':')[0]);
    }

    private sealed record Parcel((int Width, int Height) Size);

    [Fact]
    public async Task PassingRun_LogsLabelsAndRejections()
    {
        var lines = await LinesOf(static (int x) =>
        {
            Property.Assume(x != 0);
            Property.Label("not zero", x != 0);
            Property.Label("zero", x == 0);
        });

        Assert.Contains(lines, static line => line.StartsWith("Tested 100 examples, and rejected ", StringComparison.Ordinal));
        Assert.Contains("  not zero: 100%", lines);
        Assert.Contains("  zero: never", lines);
    }

    [Fact]
    public async Task ForAll_LogsTheValue()
    {
        List<string> lines = [];
        await Property.ForAll(Strategy.Booleans(), static _ => { }, new() { Logger = LoggerTo(lines) });

        Assert.Contains(lines, static line => line.StartsWith("  value: false ", StringComparison.Ordinal));
    }

    [Fact]
    public async Task ManyKinds_ShowsTheMostCommonOnes()
    {
        var lines = await LinesOf(static (ConsoleColor color) => { });

        var line = Assert.Single(lines, static line => line.StartsWith("  color: ", StringComparison.Ordinal));
        Assert.Equal(9, line.Split(", ").Length);
        Assert.Contains(", others ", line);
    }

    [Fact]
    public async Task RareLabel_FailsWithTheShare()
    {
        var failure = await Assert.ThrowsAsync<ConjectureException>(static () => CountExamples(static _ => false));

        Assert.Equal(
            "Only 0% of 200 examples had the label \"rare\", but the test asks for at least 10%. Change the strategy so that it comes up more often.",
            failure.Message);
    }

    [Fact]
    public async Task CommonLabel_RunsNoExtraExamples()
    {
        Assert.Equal(100, await CountExamples(static random => random.Below(100) < 40));
    }

    [Fact]
    public async Task LabelWithTheWantedShare_PassesForEverySeed()
    {
        var most = 0L;
        for (var seed = 1UL; seed <= 100; seed++)
        {
            most = Math.Max(most, await CountExamples(static random => random.Below(100) < 10, seed));
        }

        Assert.InRange(most, 200, ExampleTally.MostExamples);
    }

    [Fact]
    public async Task LabelWithHalfTheWantedShare_FailsForAlmostEverySeed()
    {
        var failures = 0;
        for (var seed = 1UL; seed <= 100; seed++)
        {
            try
            {
                await CountExamples(static random => random.Below(100) < 5, seed);
            }
            catch (ConjectureException)
            {
                failures++;
            }
        }

        Assert.InRange(failures, 90, 100);
    }

    [Fact]
    public async Task LabelWithoutCondition_CountsTheExamplesWithTheSameText()
    {
        var lines = await LinesOf(static (bool x) => Property.Label($"x is {x}"));

        Assert.Contains(lines, static line => line.StartsWith("  x is True: ", StringComparison.Ordinal) && line.EndsWith('%'));
        Assert.Contains(lines, static line => line.StartsWith("  x is False: ", StringComparison.Ordinal) && line.EndsWith('%'));
    }

    [Fact]
    public async Task OutOfTime_WarnsInsteadOfFailing()
    {
        List<string> lines = [];
        ConjectureSettings settings = new() { MaxExamples = 20, Seed = 1, LabelTimeLimit = TimeSpan.Zero, Logger = LoggerTo(lines) };

        await TestRunner.Run(settings, static _ =>
        {
            Thread.Sleep(2);
            Property.Label("rare", false, atLeast: 0.1);
        });

        Assert.Contains(lines, static line => line.StartsWith("Only 0% of ", StringComparison.Ordinal) && line.Contains("can be chance"));
    }

    [Fact]
    public async Task ExamplesSkippedAsAKnownBug_CountForTheirLabels()
    {
        List<string> lines = [];
        var count = 0;

        await TestRunner.Run(new() { Seed = 1, Logger = LoggerTo(lines) }, _ =>
        {
            var isBroken = ++count % 2 == 0;
            Property.Label("broken", isBroken, atLeast: 0.3);
            Property.KnownBug("#1", isBroken);
            if (isBroken)
            {
                throw new InvalidOperationException("Broken.");
            }
        });

        Assert.Contains("  broken: 50%", lines);
    }

    [Fact]
    public async Task ExampleSkippedBeforeItsLabel_DoesNotCountForIt()
    {
        List<string> lines = [];
        var count = 0;

        await TestRunner.Run(new() { Seed = 1, Logger = LoggerTo(lines) }, _ =>
        {
            var isBroken = ++count % 2 == 0;
            Property.KnownBug("#1", isBroken);
            if (isBroken)
            {
                throw new InvalidOperationException("Broken.");
            }

            Property.Label("fine", true, atLeast: 0.9);
        });

        Assert.Contains("  fine: 100%", lines);
    }

    [Fact]
    public async Task FailingExample_WinsOverRareLabel()
    {
        var count = 0;
        var result = await TestRunner.Run(new() { Seed = 1 }, _ =>
        {
            Property.Label("rare", false, atLeast: 0.1);
            if (++count > 150)
            {
                throw new InvalidOperationException("Found with the extra examples.");
            }
        });

        Assert.Equal("Found with the extra examples.", result.Failure?.Message);
    }

    [Fact]
    public async Task WithTargeting_ACommonLabelKeepsTheBudget()
    {
        var count = 0;
        await TestRunner.Run(new() { Seed = 1 }, data =>
        {
            count++;
            Property.Maximize(data.NextInteger(0, 100));
            Property.Label("always", true, atLeast: 0.9);
        });

        Assert.InRange(count, 50, 100);
    }

    [Fact]
    public async Task LabelAskedTwice_CountsAnExampleOnce()
    {
        List<string> lines = [];
        await TestRunner.Run(new() { Seed = 1, Logger = LoggerTo(lines) }, static _ =>
        {
            Property.Label("twice", true);
            Property.Label("twice", false);
        });

        Assert.Contains("  twice: 100%", lines);
    }

    [Fact]
    public async Task LabelOverItsLimit_Fails()
    {
        var failure = await Assert.ThrowsAsync<ConjectureException>(
            () => TestRunner.Run(new() { Seed = 1 }, static _ => Property.Label("often", true, atMost: 0.02)));

        Assert.StartsWith("100% of 100 examples had the label \"often\", but the test asks for at most 2%.", failure.Message);
    }

    [Fact]
    public async Task LabelOverItsLimit_ShowsTheSimplestExampleThatHadIt()
    {
        var failure = await Assert.ThrowsAsync<ConjectureException>(() => Property.ForAll(
            Strategy.Integers(0, 1000),
            static x => Property.Label("large", x >= 10, atMost: 0.02),
            new ConjectureSettings { Seed = 1 }));

        var lines = failure.Message.ReplaceLineEndings("\n").Split('\n');
        Assert.Equal("The simplest example with the label:", lines[1]);
        Assert.InRange(int.Parse(lines[2]["value = ".Length..], CultureInfo.InvariantCulture), 10, 100);
        Assert.Equal("Reproduce with: new ConjectureSettings { Seed = 0x1 }", lines[3]);
    }

    [Fact]
    public async Task LabelAtMostZero_ShowsTheExampleThatHadIt()
    {
        var count = 0;

        var failure = await Assert.ThrowsAsync<ConjectureException>(() => Property.ForAll(
            Strategy.ElementOf(["only"]),
            _ => Property.Label("never", ++count == 50, atMost: 0),
            new ConjectureSettings { Seed = 1 }));

        Assert.Contains("value = \"only\"", failure.Message);
    }

    [Fact]
    public async Task LabelThatMayBeOverItsLimit_WarnsWithTheSimplestExample()
    {
        List<string> lines = [];
        var count = 0;

        await Property.ForAll(
            Strategy.Integers(0, 1000),
            _ => Property.Label("often", ++count % 5 == 0, atMost: 0.18),
            new ConjectureSettings { Seed = 1, Logger = LoggerTo(lines), LabelTimeLimit = TimeSpan.Zero });

        var warning = lines.FindIndex(static line => line.Contains("can be chance"));
        Assert.Equal("The simplest example with the label:", lines[warning + 1]);
        Assert.StartsWith("value = ", lines[warning + 2]);
        Assert.Equal("Reproduce with: new ConjectureSettings { Seed = 0x1 }", lines[warning + 3]);
    }

    [Fact]
    public async Task LabelUnderItsShare_ShowsNoExample()
    {
        var failure = await Assert.ThrowsAsync<ConjectureException>(() => Property.ForAll(
            Strategy.Integers(0, 1000),
            static x => Property.Label("negative", x < 0, atLeast: 0.1, atMost: 0.5),
            new ConjectureSettings { Seed = 1 }));

        Assert.DoesNotContain("value = ", failure.Message);
    }

    [Fact]
    public async Task LabelAtMostZero_FailsForOneExample()
    {
        var count = 0;

        await Assert.ThrowsAsync<ConjectureException>(
            () => TestRunner.Run(new() { Seed = 1 }, _ => Property.Label("never", ++count == 50, atMost: 0)));
    }

    [Fact]
    public async Task LabelWellUnderItsLimit_NeverFails()
    {
        for (var seed = 1UL; seed <= 100; seed++)
        {
            SplittableRandom random = new(seed);

            var result = await TestRunner.Run(new() { Seed = seed }, _ => Property.Label("rare", random.Below(100) < 1, atMost: 0.02));

            Assert.True(result.Passed, $"Seed {seed}: {result.Failure?.Message}");
        }
    }

    [Fact]
    public async Task LabelWithTwiceTheAllowedShare_FailsForAlmostEverySeed()
    {
        var failures = 0;
        for (var seed = 1UL; seed <= 100; seed++)
        {
            SplittableRandom random = new(seed);
            try
            {
                await TestRunner.Run(new() { Seed = seed }, _ => Property.Label("often", random.Below(100) < 20, atMost: 0.1));
            }
            catch (ConjectureException)
            {
                failures++;
            }
        }

        Assert.InRange(failures, 90, 100);
    }

    [Fact]
    public async Task LabelWithBothLimits_PassesBetweenThemAndFailsOutside()
    {
        var count = 0;
        var inside = await TestRunner.Run(new() { Seed = 1 }, _ => Property.Label("half", ++count % 2 == 0, atLeast: 0.4, atMost: 0.6));
        var above = await Assert.ThrowsAsync<ConjectureException>(
            () => TestRunner.Run(new() { Seed = 1 }, static _ => Property.Label("all", true, atLeast: 0.4, atMost: 0.6)));
        var below = await Assert.ThrowsAsync<ConjectureException>(
            () => TestRunner.Run(new() { Seed = 1 }, static _ => Property.Label("none", false, atLeast: 0.4, atMost: 0.6)));

        Assert.True(inside.Passed);
        Assert.Contains("at most 60%", above.Message);
        Assert.Contains("at least 40%", below.Message);
    }

    [Fact]
    public async Task OutOfTimeOverTheLimit_WarnsInsteadOfFailing()
    {
        List<string> lines = [];
        var count = 0;
        ConjectureSettings settings = new() { MaxExamples = 20, Seed = 1, LabelTimeLimit = TimeSpan.Zero, Logger = LoggerTo(lines) };

        await TestRunner.Run(settings, _ =>
        {
            Thread.Sleep(2);
            Property.Label("often", ++count % 5 == 0, atMost: 0.1);
        });

        Assert.Contains(lines, static line => line.Contains("at most 10%") && line.Contains("can be chance"));
    }

    [Theory]
    [InlineData(0, 5, "atMost", "5")]
    [InlineData(10, 1, "atLeast", "10")]
    public async Task ImpossibleLimitInAProperty_IsAnErrorAboutTheValueAndNotAFailingExample(
        double atLeast, double atMost, string parameter, string value)
    {
        var examples = 0;

        var error = await Assert.ThrowsAsync<ConjectureException>(() => Property.ForAll(
            Strategy.Integers(0, 1000),
            _ =>
            {
                examples++;
                Property.Label("often", true, atLeast, atMost);
            },
            new ConjectureSettings { Seed = 1 }));

        Assert.StartsWith("The label \"often\" has a wrong limit. Must be from ", error.Message);
        Assert.Contains(value, error.Message);
        Assert.DoesNotContain("Falsifying", error.Message);
        var inner = Assert.IsType<ArgumentOutOfRangeException>(error.InnerException);
        Assert.Equal(parameter, inner.ParamName);
        Assert.Equal(1, examples);
    }

    [Fact]
    public void AtMostBelowAtLeast_SaysSo()
    {
        var error = Assert.Throws<ArgumentOutOfRangeException>(() => Property.Label("label", true, atLeast: 0.5, atMost: 0.2));

        Assert.StartsWith("Must not be below atLeast, which is 0.5.", error.Message);
        Assert.Equal("atMost", error.ParamName);
    }

    [Fact]
    public void ImpossibleLimitInAnExample_DoesNotSayThatTheExampleFailed()
    {
        using var scope = CurrentExample.StartExplicit();
        var error = Assert.Throws<ConjectureException>(() => Property.Label("often", true, atMost: 5));

        var message = TestCaseHelper.BuildExampleFailureMessage([], [], error);

        Assert.Equal(error.Message, message);
    }

    [Theory]
    [InlineData(0, -0.1)]
    [InlineData(0, 2)]
    [InlineData(0, double.NaN)]
    [InlineData(0.5, 0.4)]
    public void ImpossibleLimit_Throws(double atLeast, double atMost)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Property.Label("label", true, atLeast, atMost));
    }

    [Theory]
    [InlineData(-0.1)]
    [InlineData(10)]
    [InlineData(double.NaN)]
    public void ImpossibleShare_Throws(double atLeast)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Property.Label("label", true, atLeast));
    }

    [Fact]
    public void OutsideOfAPropertyTest_DoesNothing()
    {
        Property.Label("label", false, atLeast: 0.5);
    }

    private static async Task<long> CountExamples(Func<SplittableRandom, bool> applies, ulong seed = 1)
    {
        SplittableRandom random = new(seed);
        var result = await TestRunner.Run(
            new() { Seed = seed }, _ => Property.Label("rare", applies(random), atLeast: 0.1));
        return result.ExampleCount;
    }

    private static async Task<List<string>> LinesOf(Delegate test)
    {
        List<string> lines = [];
        var parameters = test.Method.GetParameters();
        var result = await TestRunner.RunAsync(
            new() { Seed = 1, Logger = LoggerTo(lines) },
            data => TestCaseHelper.InvokeAsync(test.Method, test.Target, SharedParameterStrategyResolver.Resolve(parameters, data)));
        Assert.True(result.Passed);
        return lines;
    }

    private static TestOutputLogger LoggerTo(List<string> lines)
    {
        return new(text => lines.AddRange(text[(text.IndexOf(']') + 2)..].Split(Environment.NewLine)), LogLevel.Information);
    }

    private sealed class BrokenCollection : IReadOnlyCollection<int>
    {
        public int Count => throw new InvalidOperationException();

        public IEnumerator<int> GetEnumerator()
        {
            throw new InvalidOperationException();
        }

        System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator()
        {
            return GetEnumerator();
        }
    }

    [Theory]
    [InlineData(100_010, false)]
    [InlineData(int.MaxValue, true)]
    public async Task Summary_SaysWhenASizeWasLimited(int maxSize, bool isLimited)
    {
        const string text = "  Sizes stopped at 100,010, although a maximum is higher, because larger examples take too long.";
        Strategy<object>[] strategies =
        [
            Strategy.Lists(Strategy.Constant(1), minSize: 10, maxSize).Select(static list => (object)list),
            Strategy.Strings("a", minLength: 10, maxSize).Select(static characters => (object)characters),
        ];

        foreach (var strategy in strategies)
        {
            List<string> lines = [];
            await Property.ForAll(strategy, static _ => { }, new() { MaxExamples = 3, Seed = 1, SaveExamples = false, Logger = LoggerTo(lines) });

            Assert.Equal(isLimited, lines.Contains(text));
        }
    }
}