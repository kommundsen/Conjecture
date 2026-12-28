// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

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
}