// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using Conjecture;
using Conjecture.Internal;

using NUnit.Framework;

namespace Conjecture.NUnit.Tests;

file sealed class PositiveInts : IStrategyProvider<int>
{
    public Strategy<int> Create() => Strategy.Integers(1, int.MaxValue);
}

/// <summary>
/// Integration tests for the NUnit [PropertyTest] execution pipeline.
/// [PropertyTest]-decorated methods ARE the tests — NUnit discovers them,
/// the attribute runs the property loop.
/// </summary>
[TestFixture]
public class NUnitPropertyExecutionTests
{
    // --- Self-exercising [PropertyTest] tests (meaningful once TestCaseHelper is wired) ---

#pragma warning disable IDE0060
    [PropertyTest(MaxExamples = 20, Seed = 1)]
    public void IntParameter_NoAssertion_Passes(int x) { }

    [PropertyTest(MaxExamples = 20, Seed = 1)]
    public async Task AsyncTaskReturn_NoAssertion_Passes(int x)
    {
        await Task.Yield();
        _ = x;
    }

    [PropertyTest(MaxExamples = 10, Seed = 1)]
    public void FromAttribute_PositiveInts_OnlyPositiveValues([From<PositiveInts>] int x)
    {
        Assert.That(x, Is.GreaterThan(0));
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