// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using Conjecture;
using Conjecture.Internal;

using Xunit;

namespace Conjecture.Xunit.V3.Tests;

/// <summary>
/// Integration tests for [PropertyTest]. The [PropertyTest]-decorated methods below ARE the tests —
/// xUnit discovers them, the attribute resolves parameter strategies, and the engine runs them.
/// </summary>
public class PropertyTestAttributeTests
{
    // --- xUnit discovery: [PropertyTest] methods that should always pass ---

#pragma warning disable IDE0060
    [PropertyTest(MaxExamples = 20, Seed = 1UL)]
    public void IntParameter_NoAssertion_Passes(int x) { }

    [PropertyTest(MaxExamples = 20, Seed = 1UL)]
    public void BoolParameter_NoAssertion_Passes(bool b) { }

    [PropertyTest(MaxExamples = 20, Seed = 1UL)]
    public void MultipleParameters_IntAndBool_Passes(int x, bool b) { }
#pragma warning restore IDE0060

    // --- Failure: failing property must throw so xUnit reports it as failed.
    //     We can't put a known-failing [PropertyTest] in the test suite, so we verify
    //     via TestRunner directly that a counterexample is produced. ---

    [Fact]
    public async Task Property_FailingPredicate_ReturnsFailingResult()
    {
        ConjectureSettings settings = new() { MaxExamples = 10, Seed = 1UL };
        var result = await TestRunner.Run(settings, _ =>
            throw new InvalidOperationException("always fails"));

        Assert.False(result.Passed);
        Assert.NotNull(result.Counterexample);
    }
}