// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Globalization;
using System.Numerics;
using System.Reflection;

using Conjecture.Internal;

namespace Conjecture.Core.Tests.Internal;

public class FailureExplainerTests
{
    [Fact]
    public async Task Limit_IsExact_AndOtherArgumentIsFree()
    {
        var message = await FailureOf((string name, int count) => count <= 1000);

        Assert.Contains("name = \"\"     // every value tried fails", message);
        Assert.Contains("count = 1001  // fails from 1001 up", message);
    }

    [Fact]
    public async Task DoubleLimit_ShowsTheRoundNumber()
    {
        Assert.Contains("price = 1001  // fails above 1000", await FailureOf((double price) => !(price > 1000)));
    }

    [Fact]
    public async Task Window_HasBothLimits()
    {
        Assert.Contains("age = 13  // fails from 13 to 19", await FailureOf((int age) => age is < 13 or > 19));
    }

    [Fact]
    public async Task LargeIntegers_HaveLimits()
    {
        var limit = Int128.Parse("100000000000000000000", CultureInfo.InvariantCulture);

        Assert.Contains("// fails from 100000000000000000001 up", await FailureOf((Int128 x) => x <= limit));
        Assert.Contains("// fails from 100000000000000000001 up", await FailureOf((UInt128 x) => x <= (UInt128)limit));
        Assert.Contains("// fails from 100000000000000000001 up", await FailureOfAll(Strategy.Integers(0, BigInteger.Pow(10, 30)), x => x <= limit));
    }

    [Theory]
    [InlineData("1000")]
    [InlineData("249.95")]
    [InlineData("0")]
    [InlineData("-3.5")]
    public async Task DecimalLimit_IsExact(string text)
    {
        var limit = decimal.Parse(text, CultureInfo.InvariantCulture);

        Assert.Contains($"// fails above {text}", await FailureOf((decimal price) => price <= limit));
        Assert.Contains($"// fails from {text} up", await FailureOf((decimal price) => price < limit));
        Assert.Contains($"// fails below {text}", await FailureOf((decimal price) => price >= limit));
        Assert.Contains($"// fails up to {text}", await FailureOf((decimal price) => price > limit));
    }

    [Fact]
    public async Task DecimalLimit_BetweenRoundNumbers_IsFound()
    {
        Assert.Contains("// fails from 0.3333333333333333333333333334 up", await FailureOf((decimal x) => x <= 1m / 3));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public async Task DecimalWindow_ShowsRoundNumbers(ulong seed)
    {
        Assert.Contains("// fails from 10 to 20.5", await FailureOf((decimal x) => x is < 10 or > 20.5m, seed: seed));
        Assert.Contains("// fails above 10 and up to 20.5", await FailureOf((decimal x) => x is <= 10 or > 20.5m, seed: seed));
        Assert.Contains("// fails from 10 and below 20.5", await FailureOf((decimal x) => x is < 10 or >= 20.5m, seed: seed));
    }

    [Fact]
    public async Task DecimalRange_HasLimit()
    {
        Assert.Contains("// fails above 99.5", await FailureOfAll(Strategy.Decimals(0m, 500m), x => x <= 99.5m));
    }

    [Fact]
    public async Task DateTimeLimit_IsExact()
    {
        DateTime limit = new(2024, 2, 29, 12, 30, 0);

        Assert.Contains("// fails after 2024-02-29T12:30:00", await FailureOf((DateTime when) => when <= limit));
        Assert.Contains("when = 2024-02-29T12:30:00  // fails from 2024-02-29T12:30:00 on", await FailureOf((DateTime when) => when < limit));
        Assert.Contains("// fails before 2024-02-29T12:30:00", await FailureOf((DateTime when) => when >= limit));
    }

    [Fact]
    public async Task OtherTimes_HaveLimits()
    {
        DateTimeOffset moment = new(2024, 2, 29, 0, 0, 0, TimeSpan.Zero);
        DateOnly day = new(2024, 2, 29);
        TimeOnly noon = new(12, 0);
        var hour = TimeSpan.FromHours(1);

        Assert.Contains("// fails after 2024-02-29T00:00:00+00:00", await FailureOf((DateTimeOffset x) => x <= moment));
        Assert.Contains("x = 2024-03-01  // fails from 2024-03-01 on", await FailureOf((DateOnly x) => x <= day));
        Assert.Contains("x = 12:00:00  // fails from 12:00:00 on", await FailureOf((TimeOnly x) => x < noon));
        Assert.Contains("// fails above 01:00:00", await FailureOf((TimeSpan x) => x <= hour));
    }

    [Fact]
    public async Task ComparedArguments_NameTheValueThatPasses()
    {
        Assert.Contains("a = 0   // every value tried fails, except -1", await FailureOf((int a, int b) => a == b));
    }

    [Fact]
    public async Task ArgumentsThatPassTogether_AreMentioned()
    {
        Assert.Contains("changed one at a time", await FailureOf((int a, int b) => a % 2 != 0 && b % 2 != 0));
    }

    [Fact]
    public async Task NoPattern_HasNoRemark()
    {
        Assert.DoesNotContain("//", await FailureOf((int x) => !(x > 10 && x % 2 != 0)));
    }

    [Fact]
    public async Task Size_HasLimit()
    {
        Assert.Contains("// fails with 3 or more items", await FailureOf((List<int> items) => items.Count < 3));
        Assert.Contains("// fails only when empty", await FailureOf((string text) => text.Length > 0));
    }

    [Fact]
    public async Task ValuesOutsideOfTheStrategy_AreNotTried()
    {
        List<int> seen = [];

        var message = await FailureOfAll(Strategy.Integers(5, 300), x =>
        {
            seen.Add(x);
            return x < 5;
        });

        Assert.Contains("value = 5  // every value tried fails", message);
        Assert.All(seen, x => Assert.InRange(x, 5, 300));
    }

    [Fact]
    public async Task FilteredNumbers_AreOnlyTriedWhenTheyFit()
    {
        List<int> seen = [];

        var message = await FailureOfAll(Strategy.Integers<int>().Where(x => x % 2 == 0), x =>
        {
            seen.Add(x);
            return x <= 1000;
        });

        Assert.Contains("value = 1002  // fails from 1002 up", message);
        Assert.All(seen, x => Assert.Equal(0, x % 2));
    }

    [Fact]
    public async Task ChangedNumbers_HaveNoLimit()
    {
        Assert.DoesNotContain("//", await FailureOfAll(Strategy.Integers(0, 1_000_000).Select(x => x * 2), x => x <= 1000));
    }

    [Fact]
    public async Task OtherException_IsNotTheSameFailure()
    {
        var message = await FailureOf((int x) => x switch
        {
            > 2000 => throw new InvalidDataException(),
            > 1000 => throw new FormatException(),
            _ => true,
        }, seed: 3);

        Assert.True(
            message.Contains("x = 1001  // fails like this from 1001 to 2000") || message.Contains("x = 2001  // fails like this from 2001 up"),
            message);
    }

    [Fact]
    public async Task ForAll_ExplainsItsValue()
    {
        Assert.Contains("value = 1001  // fails from 1001 up", await FailureOfAll(Strategy.Integers<int>(), x => x <= 1000));
    }

    [Fact]
    public async Task Off_HasNoRemark()
    {
        Assert.DoesNotContain("//", await FailureOf((int count) => count <= 1000, isOn: false));
    }

    [Fact]
    public async Task SlowTest_StopsAtTheTimeLimit()
    {
        var parameters = ((Delegate)((int x) => true)).Method.GetParameters();
        var experiments = 0;

        var result = await TestRunner.RunAsync(
            new() { Seed = 1, SaveExamples = false, ExplainTimeLimit = TimeSpan.FromMilliseconds(100) },
            async data =>
            {
                _ = SharedParameterStrategyResolver.Resolve(parameters, data);
                if (data.Experiment is not null)
                {
                    experiments++;
                    await Task.Delay(30);
                }

                throw new FormatException();
            });

        Assert.InRange(experiments, 1, 5);
        Assert.Empty(result.Explanation!.Remarks);
    }

    private static async Task<string> FailureOf(Delegate property, bool isOn = true, ulong seed = 1)
    {
        var parameters = property.Method.GetParameters();
        var result = await TestRunner.Run(
            new() { Seed = seed, MaxExamples = 5000, SaveExamples = false, ExplainFailures = isOn },
            data => TestCaseHelper.ThrowIfFalse(property.Method.Invoke(
                property.Target, BindingFlags.DoNotWrapExceptions, null, SharedParameterStrategyResolver.Resolve(parameters, data), null)));
        return TestCaseHelper.BuildFailureMessage(result, parameters, withStackTrace: false);
    }

    private static async Task<string> FailureOfAll<T>(Strategy<T> strategy, Func<T, bool> property)
    {
        var failure = await Assert.ThrowsAsync<PropertyFailedException>(() => Property.ForAll(
            strategy, property, new() { Seed = 1, MaxExamples = 5000 }, TestContext.Current.CancellationToken));
        return failure.Message;
    }
}
