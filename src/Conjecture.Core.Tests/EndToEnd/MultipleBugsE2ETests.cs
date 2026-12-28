// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Text.RegularExpressions;

using Conjecture.Internal;

namespace Conjecture.Core.Tests.EndToEnd;

/// <summary>A run reports each different failure once (ADR-0076).</summary>
public sealed class MultipleBugsE2ETests : IDisposable
{
    private readonly string folder = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());

    public void Dispose()
    {
        if (Directory.Exists(folder))
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    private static ConjectureSettings Settings(ulong seed = 1)
    {
        return new() { MaxExamples = 500, Seed = seed, SaveExamples = false };
    }

    private static void TwoBugs(ulong value)
    {
        if (value >= 900)
        {
            throw new FormatException("large");
        }

        if (value % 10 == 7)
        {
            throw new InvalidOperationException("seven");
        }
    }

    private static List<(string Message, ulong Value)> Failures(TestRunResult result)
    {
        return [.. result.OtherFailures.Prepend(result).Select(static r => (r.Failure!.Message, r.Counterexample![0].Value)).Order()];
    }

    [Fact]
    public async Task Run_TwoBugs_ShrinksBoth()
    {
        for (var seed = 0UL; seed < 20; seed++)
        {
            var result = await TestRunner.Run(Settings(seed), data => TwoBugs(data.NextInteger(0, 1000)));

            Assert.False(result.Passed);
            Assert.Equal([("large", 900UL), ("seven", 7UL)], Failures(result));
        }
    }

    [Fact]
    public async Task Run_SameExceptionFromTwoAssertions_ReportsBoth()
    {
        var result = await TestRunner.Run(Settings(), data =>
        {
            var value = data.NextInteger(0, 1000);
            Assert.True(value <= 500, "large");
            Assert.True(value % 10 != 7, "seven");
        });

        Assert.Equal(["large", "seven"], Failures(result).Select(static f => f.Message.Split(Environment.NewLine)[0]));
    }

    [Fact]
    public async Task Run_OneBugWithDifferentMessages_ReportsOne()
    {
        for (var seed = 0UL; seed < 20; seed++)
        {
            var result = await TestRunner.Run(Settings(seed), data =>
            {
                var value = data.NextInteger(0, 1000);
                Assert.True(value <= 5, $"{value} is too large");
            });

            Assert.Empty(result.OtherFailures);
            Assert.Equal(6UL, result.Counterexample![0].Value);
        }
    }

    [Fact]
    public async Task Run_SameCallTwiceInOneStatement_ReportsOne()
    {
        for (var seed = 0UL; seed < 20; seed++)
        {
            var result = await TestRunner.Run(Settings(seed), data =>
            {
                var (price, amount) = (Number(data), Number(data));
                _ = (decimal)price + (decimal)amount;
            });

            // The stack traces look the same, so two failures would only confuse.
            Assert.False(result.Passed);
            Assert.Empty(result.OtherFailures);
        }

        static double Number(ConjectureData data)
        {
            return data.NextInteger(0, 5) == 5 ? double.NaN : 1;
        }
    }

    [Fact]
    public async Task Run_DifferentCallsInOneStatement_ReportsBoth()
    {
        var result = await TestRunner.Run(Settings(), data =>
        {
            var (number, date) = (data.NextInteger(0, 5) == 5 ? "x" : "1", data.NextInteger(0, 5) == 5 ? "x" : "2026-01-01");
            _ = (int.Parse(number), DateOnly.Parse(date));
        });

        Assert.Single(result.OtherFailures);
    }

    [Fact]
    public async Task Run_TwoStatementsOnOneLine_ReportsBoth()
    {
        var result = await TestRunner.Run(Settings(), data =>
        {
            var value = data.NextInteger(0, 1000);
#pragma warning disable format
            Assert.True(value <= 500, "large"); Assert.True(value % 10 != 7, "seven");
#pragma warning restore format
        });

        Assert.Single(result.OtherFailures);
    }

    [Fact]
    public async Task Run_BugThatOnlyShrinkingFinds_IsReported()
    {
        // Only the numbers from 1 to 3 have the second bug, and there are too many numbers to draw one of them.
        var result = await TestRunner.Run(Settings() with { MaxExamples = 5 }, data =>
        {
            var value = data.NextInteger(0, ulong.MaxValue);
            if (value is >= 1 and <= 3)
            {
                throw new FormatException("small");
            }

            Assert.True(value <= 3, "large");
        });

        Assert.Equal([("large", 4UL), ("small", 1UL)], Failures(result));
    }

    [Fact]
    public async Task Run_ManyBugs_StopsAtTheMost()
    {
        var examples = 0;
        var result = await TestRunner.Run(Settings() with { MaxExamples = 100_000, ExplainFailures = false }, data =>
        {
            examples++;
            Exception failure = data.NextInteger(0, 9) switch
            {
                0 => new InvalidOperationException(),
                1 => new FormatException(),
                2 => new ArgumentException(),
                3 => new IndexOutOfRangeException(),
                4 => new KeyNotFoundException(),
                5 => new TimeoutException(),
                6 => new NullReferenceException(),
                7 => new OverflowException(),
                8 => new InvalidCastException(),
                _ => new NotSupportedException(),
            };
            throw failure;
        });

        Assert.Equal(DifferentFailures.Most - 1, result.OtherFailures.Count);
        Assert.InRange(examples, DifferentFailures.Most, 1000);
    }

    [Fact]
    public async Task Run_TurnedOff_ReportsTheFirst()
    {
        var result = await TestRunner.Run(Settings() with { ReportMultipleBugs = false }, data => TwoBugs(data.NextInteger(0, 1000)));

        Assert.Empty(result.OtherFailures);
    }

    [Fact]
    public async Task Run_WithADuration_ReportsTheBugsOfTheRoundThatFails()
    {
        var result = await TestRunner.Run(
            Settings() with { Duration = TimeSpan.FromSeconds(30) }, data => TwoBugs(data.NextInteger(0, 1000)));

        Assert.Equal([("large", 900UL), ("seven", 7UL)], Failures(result));
    }

    [Fact]
    public async Task Run_NoDrawnValues_StopsAtTheFirstFailure()
    {
        var examples = 0;

        await TestRunner.Run(Settings() with { ExplainFailures = false }, _ =>
        {
            examples++;
            throw new InvalidOperationException();
        });

        Assert.Equal(1, examples);
    }

    [Fact]
    public async Task Run_TimeIsUp_StopsLookingForOtherBugs()
    {
        var generated = 0;
        var settings = Settings() with { MaxExamples = 1_000_000, OtherBugsTimeLimit = TimeSpan.FromMilliseconds(50), ExplainFailures = false };

        var result = await TestRunner.Run(settings, data =>
        {
            generated += data.IsReplay ? 0 : 1;
            Assert.True(data.NextInteger(0, 1000) <= 5);
        });

        Assert.False(result.Passed);
        Assert.InRange(generated, 2, 999_999);
    }

    [Fact]
    public async Task Run_ErrorOfConjectureAfterAFailure_StillReportsTheFailure()
    {
        var failed = false;

        var result = await TestRunner.Run(Settings(), data =>
        {
            var value = data.NextInteger(0, 1000);
            if (failed && !data.IsReplay)
            {
                throw new ConjectureException("too slow");
            }

            failed |= value > 5;
            Assert.True(value <= 5, "large");
        });

        Assert.Equal("large", result.Failure!.Message);
    }

    [Fact]
    public async Task Run_SavedExamples_KeepsTheBugsThatAreLeft()
    {
        ExampleDatabase db = new(folder);
        var settings = Settings() with { Seed = null, SaveExamples = true };
        TestRunResult result;
        do
        {
            result = await TestRunner.Run(settings, data => TwoBugs(data.NextInteger(0, 1000)), db, "Test");
        }
        while (result.Passed);

        Assert.Equal(result.OtherFailures.Count + 1, db.Load("Test")!.Count);

        db.SaveAll("Test", [[IRNode.ForInteger(950, 0, 1000)], [IRNode.ForInteger(17, 0, 1000)]]);
        var again = await TestRunner.Run(settings, data => TwoBugs(data.NextInteger(0, 1000)), db, "Test");
        Assert.Null(again.Seed);
        Assert.Equal([("large", 900UL), ("seven", 7UL)], Failures(again));

        // One of them is fixed, and the other one isn't forgotten.
        var left = await TestRunner.Run(settings, data => Assert.True(data.NextInteger(0, 1000) % 10 != 7, "seven"), db, "Test");
        Assert.Null(left.Seed);
        Assert.Equal(7UL, Assert.Single(Assert.Single(db.Load("Test")!)).Value);
    }

    [Fact]
    public async Task Run_SavedExamplesAndTurnedOff_KeepsTheOnesItDidNotTry()
    {
        ExampleDatabase db = new(folder);
        db.SaveAll("Test", [[IRNode.ForInteger(900, 0, 1000)], [IRNode.ForInteger(7, 0, 1000)]]);

        var result = await TestRunner.Run(
            Settings() with { Seed = null, SaveExamples = true, ReportMultipleBugs = false }, data => TwoBugs(data.NextInteger(0, 1000)), db, "Test");

        Assert.Empty(result.OtherFailures);
        Assert.Equal([900UL, 7UL], db.Load("Test")!.Select(static nodes => nodes[0].Value));
    }

    [Fact]
    public async Task ForAll_TwoBugs_ShowsBothInTheMessage()
    {
        var failure = await Assert.ThrowsAsync<PropertyFailedException>(() =>
            Property.ForAll(Strategy.Integers(0UL, 1000UL), TwoBugs, Settings()));

        var message = failure.Message;
        Assert.StartsWith("Found 2 different failures.", message);
        Assert.Matches("(?s)Failure 1 of 2:.*value = .*Failure 2 of 2:.*value = .*Exception: (large|seven).*TwoBugs", message);
        Assert.Contains("value = 900", message);
        Assert.Contains("value = 7", message);
        Assert.Equal(2, Regex.Count(message, "Reproduce with"));

        // The test framework shows the first one, after the message.
        Assert.EndsWith($"{Environment.NewLine}{Environment.NewLine}The exception below is from failure 1.", message);
        Assert.DoesNotContain(failure.InnerException!.Message, message);
    }

    private sealed class TwoBugMachine : IStateMachineAsync<int, int>
    {
        public ValueTask<int> InitialState(CancellationToken cancellationToken)
        {
            return new(0);
        }

        public IEnumerable<Strategy<int>> Commands(int state)
        {
            return [Strategy.Integers(0, 20)];
        }

        public ValueTask<int> RunCommand(int state, int command, CancellationToken cancellationToken)
        {
            return command == 3 ? throw new FormatException("three") : new(state + command);
        }

        public ValueTask Invariant(int state, CancellationToken cancellationToken)
        {
            return state > 30 ? throw new InvalidOperationException("over 30") : ValueTask.CompletedTask;
        }
    }

    [Fact]
    public async Task ForAll_StateMachineWithTwoBugs_ShowsTheStepsOfBoth()
    {
        var failure = await Assert.ThrowsAsync<PropertyFailedException>(() => Property.ForAll(new TwoBugMachine(), settings: Settings()));

        Assert.Equal(2, Regex.Count(failure.Message, "Executed steps:"));
        Assert.Contains("✗[0] 3", failure.Message);
    }

    [Fact]
    public async Task WithExtraExamples_KeepsTheOtherFailures()
    {
        var result = await TestRunner.Run(Settings(), data => TwoBugs(data.NextInteger(0, 1000)));

        var more = TestRunResult.WithExtraExamples(result, 3);

        Assert.Equal(result.OtherFailures.Select(static r => r.ExampleCount + 3), more.OtherFailures.Select(static r => r.ExampleCount));
    }

    internal static void Method(ulong value)
    {
        TwoBugs(value);
    }

    [Fact]
    public async Task ExportReproduction_TwoBugs_WritesAFileForEach()
    {
        var method = typeof(MultipleBugsE2ETests).GetMethod(nameof(Method), System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!;
        var settings = Settings() with { ExportReproduction = true, ReproductionPath = folder };
        var result = await TestRunner.Run(settings, data => Method((ulong)SharedParameterStrategyResolver.Resolve(method.GetParameters(), data)[0]!));

        ReproFileBuilder.Export(result, settings, typeof(MultipleBugsE2ETests), method, TestFramework.Xunit);

        Assert.Equal(result.OtherFailures.Count + 1, Directory.GetFiles(folder).Length);
        Assert.NotEmpty(result.OtherFailures);
        Assert.Contains(Directory.GetFiles(folder), static file => file.EndsWith("_2.cs", StringComparison.Ordinal));
    }
}