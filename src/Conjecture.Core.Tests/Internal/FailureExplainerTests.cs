// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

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
    public async Task ComparedArguments_NameTheValueThatPasses()
    {
        Assert.Contains("a = 0   // every value tried fails, except -1", await FailureOf((int a, int b) => a == b));
    }

    [Fact]
    public async Task NoPattern_HasNoRemark()
    {
        Assert.DoesNotContain("//", await FailureOf((int x) => !(x > 10 && x % 2 != 0)));
    }

    [Fact]
    public async Task ForAll_ExplainsItsValue()
    {
        var failure = await Assert.ThrowsAsync<PropertyFailedException>(() => Property.ForAll(
            Strategy.Integers<int>(), x => x <= 1000, new() { Seed = 1, ExplainFailures = true }, TestContext.Current.CancellationToken));

        Assert.Contains("value = 1001  // fails from 1001 up", failure.Message);
    }

    [Fact]
    public async Task Off_HasNoRemark()
    {
        Assert.DoesNotContain("//", await FailureOf((int count) => count <= 1000, isOn: false));
    }

    private static async Task<string> FailureOf(Delegate property, bool isOn = true)
    {
        var parameters = property.Method.GetParameters();
        var result = await TestRunner.Run(
            new() { Seed = 1, MaxExamples = 5000, SaveExamples = false, ExplainFailures = isOn },
            data => TestCaseHelper.ThrowIfFalse(property.Method.Invoke(
                property.Target, BindingFlags.DoNotWrapExceptions, null, SharedParameterStrategyResolver.Resolve(parameters, data), null)));
        return TestCaseHelper.BuildFailureMessage(result, parameters, withStackTrace: false);
    }
}