// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Reflection;

using Conjecture;
using Conjecture.Internal;

using Xunit;

namespace Conjecture.Xunit.V3.Tests;

/// <summary>
/// Integration tests for [Example] + [PropertyTest] wiring.
/// The [PropertyTest]-decorated methods below ARE tests — xUnit discovers and executes them.
/// </summary>
public class PropertyTestAttributeExampleTests
{
    // ── Happy-path: explicit examples run, generated still run ──────────────

#pragma warning disable IDE0060
    [Example(0, 0)]
    [PropertyTest(MaxExamples = 5, Seed = 1UL)]
    public void TwoInts_SingleExample_BothExplicitAndGeneratedPass(int x, int y) { }

    [Example(1, 2)]
    [Example(3, 4)]
    [PropertyTest(MaxExamples = 3, Seed = 1UL)]
    public void TwoInts_MultipleExamples_AllExecuteWithoutError(int x, int y) { }
#pragma warning restore IDE0060

    [Example(5)]
    [PropertyTest(MaxExamples = 5, Seed = 1UL)]
    public void Maximize_InSample_DoesNothing(int x)
    {
        Property.Maximize(x);
        Property.Minimize(x, "low");
    }

    // ── Failure message for explicit example ────────────────────────────────

    [Fact]
    public void BuildExampleFailureMessage_ContainsParamNamesAndArgValues()
    {
        var parameters = GetParams(nameof(TwoIntHelper));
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
        var parameters = GetParams(nameof(TwoIntHelper));
        object?[] example = [0, 0];
        Exception failure = new("fail");

        var message = TestCaseHelper.BuildExampleFailureMessage(example, parameters, failure);

        Assert.Contains("explicit", message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void BuildExampleFailureMessage_ContainsInnerExceptionMessage()
    {
        var parameters = GetParams(nameof(TwoIntHelper));
        object?[] example = [1, 2];
        Exception failure = new InvalidOperationException("specific failure reason");

        var message = TestCaseHelper.BuildExampleFailureMessage(example, parameters, failure);

        Assert.Contains("specific failure reason", message);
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
        typeof(PropertyTestAttributeExampleTests)
            .GetMethod(methodName, BindingFlags.NonPublic | BindingFlags.Static)!
            .GetParameters();

#pragma warning disable IDE0060
    private static void TwoIntHelper(int x, int y) { }
#pragma warning restore IDE0060
}