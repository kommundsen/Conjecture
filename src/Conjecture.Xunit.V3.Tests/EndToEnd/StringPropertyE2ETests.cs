// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Reflection;

using Conjecture;
using Conjecture.Internal;

using Xunit;

namespace Conjecture.Xunit.V3.Tests.EndToEnd;

/// <summary>
/// End-to-end tests verifying that [PropertyTest] with string parameters
/// runs, shrinks to minimal length, and produces formatted failure messages.
/// </summary>
public class StringPropertyE2ETests
{
    // [PropertyTest]-decorated method xUnit discovers directly — must pass.
#pragma warning disable IDE0060
    [PropertyTest(MaxExamples = 20, Seed = 1UL)]
    public void StringParameter_NoAssertion_Passes(string s) { }

    private static void StringMethod(string s) { }
#pragma warning restore IDE0060

    private static ParameterInfo[] Params(string methodName) =>
        typeof(StringPropertyE2ETests)
            .GetMethod(methodName, BindingFlags.NonPublic | BindingFlags.Static)!
            .GetParameters();

    // --- [PropertyTest] with string param runs MaxExamples without exception ---

    [Fact]
    public async Task StringParameter_PassingProperty_RunsMaxExamplesWithoutException()
    {
        var count = 0;
        ConjectureSettings settings = new() { MaxExamples = 50, Seed = 1UL };
        var parameters = Params(nameof(StringMethod));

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