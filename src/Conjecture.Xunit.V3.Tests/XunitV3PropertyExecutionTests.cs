// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using Conjecture;
using Conjecture.Internal;

using Xunit;

namespace Conjecture.Xunit.V3.Tests;

file sealed class PositiveInts : IStrategyProvider<int>
{
    public Strategy<int> Create() => Strategy.Integers(1, int.MaxValue);
}

/// <summary>
/// Integration tests for the xUnit v3 [PropertyTest] execution pipeline.
/// [PropertyTest]-decorated methods below ARE the tests — xUnit v3 discovers them,
/// the attribute resolves parameter strategies, and the engine runs them.
/// </summary>
public class XunitV3PropertyExecutionTests
{
    // --- xUnit v3 discovery: [PropertyTest] methods that should always pass ---

#pragma warning disable IDE0060
    [PropertyTest(MaxExamples = 20, Seed = 1)]
    public void IntParameter_NoAssertion_Passes(int x) { }

    [PropertyTest(MaxExamples = 20, Seed = 1)]
    public void BoolParameter_NoAssertion_Passes(bool b) { }

    [PropertyTest(MaxExamples = 20, Seed = 1)]
    public async Task AsyncTaskReturn_NoAssertion_Passes(int x)
    {
        await Task.Yield();
        _ = x;
    }

    [PropertyTest(MaxExamples = 10, Seed = 1)]
    public void FromAttribute_PositiveInts_OnlyPositiveValues([From<PositiveInts>] int x)
    {
        Assert.True(x > 0);
    }

    [PropertyTest(MaxExamples = 5, Seed = 1)]
    [Example(0, 0)]
    public void ExampleAttribute_ExplicitCaseRunsAlongGenerated(int a, int b)
    {
        _ = a;
        _ = b;
    }
#pragma warning restore IDE0060
}