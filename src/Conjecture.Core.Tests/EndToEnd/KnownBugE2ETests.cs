// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using Conjecture.Internal;

using Microsoft.Extensions.Logging;

namespace Conjecture.Core.Tests.EndToEnd;

/// <summary>What <see cref="Property.KnownBug(string, bool)"/> skips and says.</summary>
public sealed class KnownBugE2ETests : IDisposable
{
    private readonly string folder = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
    private readonly List<string> output = [];

    public void Dispose()
    {
        if (Directory.Exists(folder))
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    private ConjectureSettings Settings()
    {
        return new() { MaxExamples = 500, Seed = 1, SaveExamples = false, Logger = TestOutputLogger.FromWriteLine(output.Add) };
    }

    private static void TwoBugs(int value)
    {
        if (value >= 100)
        {
            throw new FormatException("large");
        }

        if (value % 10 == 7)
        {
            throw new InvalidOperationException("seven");
        }
    }

    [Fact]
    public async Task Condition_SkipsTheBugAndFindsTheOther()
    {
        var failure = await Assert.ThrowsAsync<PropertyFailedException>(() => Property.ForAll(Strategy.Integers(0, 1000), value =>
        {
            Property.KnownBug("#1", value >= 100);
            TwoBugs(value);
        }, Settings()));

        Assert.Equal("seven", failure.InnerException!.Message);
        Assert.Contains("value = 7", failure.Message);
        Assert.DoesNotContain("large", failure.Message);
    }

    [Fact]
    public async Task Exception_SkipsTheBugAndFindsTheOther()
    {
        var failure = await Assert.ThrowsAsync<PropertyFailedException>(() => Property.ForAll(Strategy.Integers(0, 1000), async value =>
        {
            Property.KnownBug("#2", exception => exception is InvalidOperationException);
            await Task.Yield();
            TwoBugs(value);
        }, Settings()));

        Assert.Equal("large", failure.InnerException!.Message);
        Assert.DoesNotContain("seven", failure.Message);
    }

    [Fact]
    public async Task AllBugsKnown_PassesAndSaysHowManyItSkipped()
    {
        await Property.ForAll(Strategy.Integers(0, 200), value =>
        {
            Property.KnownBug("#1", value >= 100);
            Property.KnownBug("#2", exception => exception is InvalidOperationException);
            TwoBugs(value);
        }, Settings());

        var summary = Assert.Single(output, static line => line.Contains("Tested 500 examples."));
        Assert.Matches("known bug \"#1\": skipped \\d+ failing examples", summary);
        Assert.Matches("known bug \"#2\": skipped \\d+ failing examples", summary);
    }

    [Fact]
    public async Task BugThatNoLongerFails_MayBeFixed()
    {
        await Property.ForAll(Strategy.Integers(0, 200), value =>
        {
            Property.KnownBug("#1", value >= 100);
            Property.KnownBug("#2", static _ => true);
            Property.KnownBug("#3", value > 1000);
        }, Settings());

        var summary = Assert.Single(output, static line => line.Contains("Tested 500 examples."));
        Assert.Matches("known bug \"#1\": may be fixed, because \\d+ examples passed that could fail with it", summary);
        Assert.Contains("known bug \"#2\": may be fixed, because 500 examples passed", summary);
        Assert.Contains("known bug \"#3\": no example could fail with it", summary);
    }

    [Fact]
    public async Task EveryExampleFailsWithTheBug_SaysThatNothingWasTested()
    {
        var failure = await Assert.ThrowsAsync<ConjectureException>(() => Property.ForAll(Strategy.Integers<int>(), static (int _) =>
        {
            Property.KnownBug("#1", true);
            throw new InvalidOperationException();
        }, Settings()));

        Assert.Contains("0 tested", failure.Message);
        Assert.Contains("It failed with the known bug \"#1\".", failure.Message);
    }

    [Fact]
    public async Task SavedExampleOfAKnownBug_IsDeleted()
    {
        ExampleDatabase db = new(folder);
        db.SaveAll("Test", [[IRNode.ForInteger(900, 0, 1000)]]);

        var result = await TestRunner.Run(Settings() with { Seed = null, SaveExamples = true }, data =>
        {
            Property.KnownBug("#1", static exception => exception.Message == "large");
            if (data.NextInteger(0, 1000) >= 900)
            {
                throw new FormatException("large");
            }
        }, db, "Test");

        Assert.True(result.Passed);
        Assert.Null(db.Load("Test"));
    }

    [Fact]
    public async Task KnownBug_DoesNotHideAMissingStrategyOrAssumption()
    {
        var failure = await Assert.ThrowsAsync<ConjectureException>(() => Property.ForAll(Strategy.Integers<int>(), static (int _) =>
        {
            Property.KnownBug("#1", true);
            throw new ConjectureException("broken test");
        }, Settings()));

        Assert.Equal("broken test", failure.Message);
    }

    /// <summary>Has a bug when its second call fails and, from 5 up, another one when its first call fails.</summary>
    private static Task CallTwice(Faults faults, int value)
    {
        var first = false;
        var second = false;
        var done = faults.Run(() =>
        {
            faults.Point("first");
            first = true;
            faults.Point("second");
            second = true;
        });
        if (!done && value >= 5 && !first)
        {
            throw new InvalidOperationException("first bug");
        }

        return !done && first && !second ? throw new FormatException("second bug") : Task.CompletedTask;
    }

    [Fact]
    public async Task ForAllFaults_KnownBugAtOneCall_StillTestsTheLaterCalls()
    {
        var failure = await Assert.ThrowsAsync<PropertyFailedException>(() => Property.ForAll(Strategy.Integers(5, 100), async value =>
        {
            Property.KnownBug("#1", static exception => exception is InvalidOperationException);
            await Property.ForAllFaults(faults => CallTwice(faults, value));
        }, Settings()));

        Assert.Contains("second bug", failure.ToString());
        Assert.DoesNotContain("first bug", failure.ToString());
    }

    [Fact]
    public async Task ForAllFaults_AllBugsKnown_PassesAndCountsThem()
    {
        await Property.ForAll(Strategy.Integers(0, 100), async value =>
        {
            Property.KnownBug("#1", static exception => exception is InvalidOperationException);
            Property.KnownBug("#2", static exception => exception.Message.StartsWith("Fails when second", StringComparison.Ordinal));
            await Property.ForAllFaults(faults => CallTwice(faults, value));
        }, Settings());

        var summary = Assert.Single(output, static line => line.Contains("Tested 500 examples."));
        Assert.Matches("known bug \"#1\": skipped \\d+ failing examples", summary);
        Assert.Contains("known bug \"#2\": skipped 500 failing examples", summary);
    }

    [Fact]
    public async Task ForAllFaults_TwoBugs_ShowsWhatBothThrew()
    {
        var failure = await Assert.ThrowsAsync<PropertyFailedException>(() => Property.ForAll(
            Strategy.Integers(0, 100), value => Property.ForAllFaults(faults => CallTwice(faults, value)), Settings()));

        Assert.StartsWith("Found 2 different failures.", failure.Message);
        Assert.Contains("first bug", failure.ToString());
        Assert.Contains("second bug", failure.ToString());
    }

    [Fact]
    public void OutsideOfAProperty_DoesNothing()
    {
        Property.KnownBug("#1", true);
        Property.KnownBug("#1", static _ => true);
    }

    [Fact]
    public void WrongArguments_Throw()
    {
        Assert.Throws<ArgumentException>(static () => Property.KnownBug("", true));
        Assert.Throws<ArgumentNullException>(static () => Property.KnownBug("#1", null!));
    }
}