// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Reflection;

using Conjecture;
using Conjecture.Internal;

using NUnit.Framework;

namespace Conjecture.NUnit.Tests.EndToEnd;

// Domain types decorated with [GenerateStrategy] at namespace level so the source
// generator can emit NuSourcePointStrategyProvider / NuSourceTagStrategyProvider / NuSourceEventStrategyProvider
// without nested-type FQN issues.

[GenerateStrategy]
public partial record NuSourcePoint(int X, int Y);

[GenerateStrategy]
public partial record NuSourceTag(string Label, int Value);

// NuSourceEvent contains a NuSourceTag field — generator must recurse into NuSourceTagStrategyProvider.
[GenerateStrategy]
public partial record NuSourceEvent(NuSourceTag Tag, bool Active);

// byte fields keep the shrinking raw-range in [0, 255]: RedistributionPass stays fast.
[GenerateStrategy]
public partial record NuSourceCoord(byte X, byte Y);

/// <summary>
/// End-to-end tests verifying that [GenerateStrategy] partial records, source-generated
/// providers, auto-discovery, nested types, and shrinking all integrate correctly
/// with the NUnit [PropertyTest] pipeline.
/// </summary>
[TestFixture]
public class SourceGeneratorNUnitE2ETests
{
    // ── Private helpers ─────────────────────────────────────────────────────────

#pragma warning disable IDE0060
    private static void NuSourceEventMethod(NuSourceEvent e) { }
#pragma warning restore IDE0060

    private static ParameterInfo[] Params(string methodName) =>
        typeof(SourceGeneratorNUnitE2ETests)
            .GetMethod(methodName, BindingFlags.NonPublic | BindingFlags.Static)!
            .GetParameters();

    // ── [GenerateStrategy] record + [PropertyTest] runs/passes ─────────────────────────────

#pragma warning disable IDE0060
    [PropertyTest(MaxExamples = 50, Seed = 1UL)]
    public void GenerateStrategyRecord_Property_RunsAndPasses(NuSourcePoint p) { }
#pragma warning restore IDE0060

    // ── Failing property shrinks ─────────────────────────────────────────────────

    [Test]
    public async Task GeneratedGenerateStrategy_FailingProperty_ShrinksToCounterexample()
    {
        // Use NuSourceCoord (byte fields, range [0,255]) so RedistributionPass stays
        // O(max 255 iterations) rather than O(2 billion) for full int range.
        Strategy<NuSourceCoord> strategy = new NuSourceCoordStrategyProvider().Create();
        ConjectureSettings settings = new() { MaxExamples = 100, Seed = 1UL, SaveExamples = false };

        var result = await TestRunner.Run(settings, data =>
        {
            var c = strategy.Generate(data);
            if (c.X > 5) { throw new Exception("X too large"); }
        });

        Assert.That(result.Passed, Is.False);
        Assert.That(result.Counterexample, Is.Not.Null);
        var shrunk = strategy.Generate(ConjectureData.ForRecord(result.Counterexample!));
        Assert.That(shrunk.X > 5, Is.True, $"Shrunk {shrunk} does not trigger the failure condition");
    }

    // ── Nested [GenerateStrategy] works ─────────────────────────────────────────────────

#pragma warning disable IDE0060
    [PropertyTest(MaxExamples = 50, Seed = 2UL)]
    public void NestedGenerateStrategyRecord_Property_RunsAndPasses(NuSourceEvent e) { }
#pragma warning restore IDE0060

    [Test]
    public async Task NestedGenerateStrategyRecord_PassingProperty_GeneratesValidValues()
    {
        ConjectureSettings settings = new() { MaxExamples = 30, Seed = 5UL };
        var parameters = Params(nameof(NuSourceEventMethod));

        var result = await TestRunner.Run(settings, data =>
        {
            var args = SharedParameterStrategyResolver.Resolve(parameters, data);
            var e = (NuSourceEvent)args[0];
            if (e.Tag is null) { throw new Exception("Tag must not be null"); }
        });

        Assert.That(result.Passed, Is.True);
    }
}