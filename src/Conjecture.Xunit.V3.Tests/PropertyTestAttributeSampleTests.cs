// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Reflection;

using Conjecture;
using Conjecture.Internal;

using Xunit;

namespace Conjecture.Xunit.V3.Tests;

/// <summary>
/// Integration tests for [Sample] + [PropertyTest] wiring.
/// The [PropertyTest]-decorated methods below ARE tests — xUnit discovers and executes them.
/// </summary>
public class PropertyTestAttributeSampleTests
{
    // ── Happy-path: explicit examples run, generated still run ──────────────

#pragma warning disable IDE0060
    [Sample(0, 0)]
    [PropertyTest(MaxExamples = 5, Seed = 1UL)]
    public void TwoInts_SingleExample_BothExplicitAndGeneratedPass(int x, int y) { }

    [Sample(1, 2)]
    [Sample(3, 4)]
    [PropertyTest(MaxExamples = 3, Seed = 1UL)]
    public void TwoInts_MultipleExamples_AllExecuteWithoutError(int x, int y) { }
#pragma warning restore IDE0060

    [Sample(5)]
    [PropertyTest(MaxExamples = 5, Seed = 1UL)]
    public void Maximize_InSample_DoesNothing(int x)
    {
        Property.Maximize(x);
        Property.Minimize(x, "low");
    }

    // ── Failure message for explicit example ────────────────────────────────

    [Fact]
    public void BuildSampleFailureMessage_ContainsParamNamesAndArgValues()
    {
        var parameters = GetParams(nameof(TwoIntHelper));
        SampleAttribute example = new(3, 7);
        Exception failure = new InvalidOperationException("bad value");

        var message = TestCaseHelper.BuildSampleFailureMessage(example, parameters, failure);

        Assert.Contains("x =", message);
        Assert.Contains("y =", message);
        Assert.Contains("3", message);
        Assert.Contains("7", message);
    }

    [Fact]
    public void BuildSampleFailureMessage_IndicatesExplicitExample()
    {
        var parameters = GetParams(nameof(TwoIntHelper));
        SampleAttribute example = new(0, 0);
        Exception failure = new("fail");

        var message = TestCaseHelper.BuildSampleFailureMessage(example, parameters, failure);

        Assert.Contains("explicit", message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void BuildSampleFailureMessage_ContainsInnerExceptionMessage()
    {
        var parameters = GetParams(nameof(TwoIntHelper));
        SampleAttribute example = new(1, 2);
        Exception failure = new InvalidOperationException("specific failure reason");

        var message = TestCaseHelper.BuildSampleFailureMessage(example, parameters, failure);

        Assert.Contains("specific failure reason", message);
    }

    // ── Wrong arg count throws clear error ───────────────────────────────────

    [Fact]
    public void ValidateSampleArgs_WrongCount_ThrowsArgumentException()
    {
        var twoParams = GetParams(nameof(TwoIntHelper));
        SampleAttribute wrongCount = new(1); // 1 arg for 2-param method

        var ex = Assert.Throws<ArgumentException>(
            () => TestCaseHelper.ValidateSampleArgs(wrongCount, twoParams));

        Assert.Contains("2", ex.Message);
    }

    [Fact]
    public void ValidateSampleArgs_CorrectCount_DoesNotThrow()
    {
        var twoParams = GetParams(nameof(TwoIntHelper));
        SampleAttribute correct = new(1, 2);

        // Should not throw
        TestCaseHelper.ValidateSampleArgs(correct, twoParams);
    }

    [Fact]
    public void ValidateSampleArgs_ExtraArgs_ThrowsArgumentException()
    {
        var twoParams = GetParams(nameof(TwoIntHelper));
        SampleAttribute tooMany = new(1, 2, 3); // 3 args for 2-param method

        Assert.Throws<ArgumentException>(
            () => TestCaseHelper.ValidateSampleArgs(tooMany, twoParams));
    }

    // ── Explicit examples contribute to ExampleCount ─────────────────────────

    [Fact]
    public async Task ExplicitExamples_AddedToExampleCount_InFailureResult()
    {
        // When 2 explicit examples pass and a generated one fails:
        // ExampleCount in the failure result = 2 (explicit) + 1 (generated that failed) = 3
        ConjectureSettings settings = new() { MaxExamples = 100, Seed = 1UL };

        var generated = await TestRunner.Run(settings, _ =>
            throw new Exception("always fails"));

        // Simulate: 2 explicit examples ran before the generated run
        var withExplicit = TestRunResult.WithExtraExamples(generated, extraCount: 2);

        Assert.False(withExplicit.Passed);
        Assert.Equal(generated.ExampleCount + 2, withExplicit.ExampleCount);
    }

    // ── Helpers ──────────────────────────────────────────────────────────────

    private static ParameterInfo[] GetParams(string methodName) =>
        typeof(PropertyTestAttributeSampleTests)
            .GetMethod(methodName, BindingFlags.NonPublic | BindingFlags.Static)!
            .GetParameters();

#pragma warning disable IDE0060
    private static void TwoIntHelper(int x, int y) { }
#pragma warning restore IDE0060
}