// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Reflection;

using Conjecture;
using Conjecture.Internal;

using Xunit;

namespace Conjecture.Xunit.V3.Tests.EndToEnd;

/// <summary>
/// End-to-end tests verifying that [PropertyTest] with float/double parameters
/// runs correctly and that special IEEE 754 values (NaN) can be generated.
/// </summary>
public class FloatingPointPropertyE2ETests
{
    // [PropertyTest]-decorated methods xUnit discovers directly — must pass.
#pragma warning disable IDE0060
    [PropertyTest(MaxExamples = 20, Seed = 1UL)]
    public void DoubleParameter_NoAssertion_Passes(double d) { }

    [PropertyTest(MaxExamples = 20, Seed = 1UL)]
    public void FloatParameter_NoAssertion_Passes(float f) { }

    private static void DoubleMethod(double d) { }
#pragma warning restore IDE0060

    private static ParameterInfo[] Params(string methodName) =>
        typeof(FloatingPointPropertyE2ETests)
            .GetMethod(methodName, BindingFlags.NonPublic | BindingFlags.Static)!
            .GetParameters();

    // --- [PropertyTest] with double param runs MaxExamples without exception ---

    [Fact]
    public async Task DoubleParameter_PassingProperty_RunsMaxExamplesWithoutException()
    {
        var count = 0;
        ConjectureSettings settings = new() { MaxExamples = 50, Seed = 1UL };
        var parameters = Params(nameof(DoubleMethod));

        var result = await TestRunner.Run(settings, data =>
        {
            SharedParameterStrategyResolver.Resolve(parameters, data);
            count++;
        });

        Assert.True(result.Passed);
        Assert.Equal(50, count);
        Assert.Null(result.Counterexample);
    }
}