// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Reflection;

using Conjecture;
using Conjecture.Internal;

using Xunit;

namespace Conjecture.Core.Tests;

/// <summary>
/// Tests that [PropertyTest] failure messages include formatted parameter values and the seed.
/// Drives: TestRunResult.Seed, TestCaseHelper.BuildFailureMessage.
/// </summary>
public class PropertyTestAttributeFailureMessageTests
{
    // Dummy method used to get ParameterInfo for int parameter named "x".
#pragma warning disable IDE0060
    private static void PropertyWithInt(int x) { }
    private static void PropertyWithIntAndBool(int x, bool flag) { }
    private static void TwoInts(int x, int y) { }
#pragma warning restore IDE0060

    private static ParameterInfo[] Params(string methodName) =>
        typeof(PropertyTestAttributeFailureMessageTests)
            .GetMethod(methodName, BindingFlags.NonPublic | BindingFlags.Static)!
            .GetParameters();

    [Fact]
    public async Task Run_WithSeed_ResultCarriesThatSeed()
    {
        ConjectureSettings settings = new() { MaxExamples = 10, Seed = 42UL };

        var result = await TestRunner.Run(settings, data =>
        {
            data.NextInteger(0, 100);
            throw new Exception("fail");
        });

        Assert.Equal(42UL, result.Seed);
    }

    [Fact]
    public async Task Run_WithNoSeed_ResultCarriesNonNullSeed()
    {
        ConjectureSettings settings = new() { MaxExamples = 10 };

        var result = await TestRunner.Run(settings, data =>
        {
            data.NextInteger(0, 100);
            throw new Exception("fail");
        });

        Assert.NotNull(result.Seed);
    }

    [Fact]
    public async Task BuildFailureMessage_ContainsSeedReproductionLine()
    {
        ConjectureSettings settings = new() { MaxExamples = 50, Seed = 0xDEADBEEFUL };
        var parameters = Params(nameof(PropertyWithInt));

        var result = await TestRunner.Run(settings, data =>
        {
            var args = SharedParameterStrategyResolver.Resolve(parameters, data);
            if ((int)args[0] > 5) { throw new Exception("fail"); }
        });

        Assert.False(result.Passed);
        var message = TestCaseHelper.BuildFailureMessage(result, parameters);
        Assert.Contains("Reproduce with: [PropertyTest(Seed = 0xDEADBEEF)]", message);
    }

    [Fact]
    public async Task BuildFailureMessage_MultipleParams_ContainsAllParamNames()
    {
        ConjectureSettings settings = new() { MaxExamples = 50, Seed = 7UL };
        var parameters = Params(nameof(PropertyWithIntAndBool));

        var result = await TestRunner.Run(settings, data =>
        {
            var args = SharedParameterStrategyResolver.Resolve(parameters, data);
            throw new Exception("always fail");
        });

        Assert.False(result.Passed);
        var message = TestCaseHelper.BuildFailureMessage(result, parameters);
        Assert.Contains("x =", message);
        Assert.Contains("flag =", message);
    }

    [Fact]
    public async Task Run_PassingProperty_SeedIsStillCarried()
    {
        ConjectureSettings settings = new() { MaxExamples = 5, Seed = 99UL };

        var result = await TestRunner.Run(settings, _ => { });

        Assert.True(result.Passed);
        Assert.Equal(99UL, result.Seed);
    }

    [Fact]
    public void BuildExampleFailureMessage_ContainsParamNamesAndArgValues()
    {
        var parameters = Params(nameof(TwoInts));
        object?[] example = [3, 7];
        Exception failure = new InvalidOperationException("bad value");

        var message = TestCaseHelper.BuildExampleFailureMessage(example, parameters, failure);

        Assert.Contains("x =", message);
        Assert.Contains("y =", message);
        Assert.Contains("3", message);
        Assert.Contains("7", message);
    }

    [Fact]
    public void BuildExampleFailureMessage_IndicatesExplicitExample()
    {
        var parameters = Params(nameof(TwoInts));
        object?[] example = [0, 0];
        Exception failure = new("fail");

        var message = TestCaseHelper.BuildExampleFailureMessage(example, parameters, failure);

        Assert.Contains("explicit", message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void BuildExampleFailureMessage_ContainsInnerExceptionMessage()
    {
        var parameters = Params(nameof(TwoInts));
        object?[] example = [1, 2];
        Exception failure = new InvalidOperationException("specific failure reason");

        var message = TestCaseHelper.BuildExampleFailureMessage(example, parameters, failure);

        Assert.Contains("specific failure reason", message);
    }
}