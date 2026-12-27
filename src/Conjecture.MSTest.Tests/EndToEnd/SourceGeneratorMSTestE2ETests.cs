// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Reflection;

using Conjecture;
using Conjecture.Internal;

using Microsoft.VisualStudio.TestTools.UnitTesting;


namespace Conjecture.MSTest.Tests.EndToEnd;

// Domain types decorated with [GenerateStrategy] at namespace level so the source
// generator can emit MsSourcePointStrategyProvider / MsSourceTagStrategyProvider / MsSourceEventStrategyProvider
// without nested-type FQN issues.

[GenerateStrategy]
public partial record MsSourcePoint(int X, int Y);

[GenerateStrategy]
public partial record MsSourceTag(string Label, int Value);

// MsSourceEvent contains a MsSourceTag field — generator must recurse into MsSourceTagStrategyProvider.
[GenerateStrategy]
public partial record MsSourceEvent(MsSourceTag Tag, bool Active);

// byte fields keep the shrinking raw-range in [0, 255]: RedistributionPass stays fast.
[GenerateStrategy]
public partial record MsSourceCoord(byte X, byte Y);

/// <summary>
/// End-to-end tests verifying that [GenerateStrategy] partial records, source-generated
/// providers, auto-discovery, nested types, and shrinking all integrate correctly
/// with the MSTest [PropertyTest] pipeline.
/// </summary>
[TestClass]
public class SourceGeneratorMSTestE2ETests
{
    // ── Private helpers ─────────────────────────────────────────────────────────

#pragma warning disable IDE0060
    private static void MsSourcePointMethod(MsSourcePoint p) { }
    private static void MsSourceEventMethod(MsSourceEvent e) { }
    private static void MsSourceCoordMethod(MsSourceCoord c) { }
#pragma warning restore IDE0060

    private static ParameterInfo[] Params(string methodName) =>
        typeof(SourceGeneratorMSTestE2ETests)
            .GetMethod(methodName, BindingFlags.NonPublic | BindingFlags.Static)!
            .GetParameters();

    // ── [GenerateStrategy] record + [PropertyTest] runs/passes ─────────────────────────────

#pragma warning disable IDE0060
    [PropertyTest(MaxExamples = 50, Seed = 1UL)]
    public void GenerateStrategyRecord_Property_RunsAndPasses(MsSourcePoint p) { }
#pragma warning restore IDE0060

    // ── Failing property shrinks ─────────────────────────────────────────────────

    [TestMethod]
    public async Task GeneratedGenerateStrategy_FailingProperty_ShrinksToCounterexample()
    {
        // Use MsSourceCoord (byte fields, range [0,255]) so RedistributionPass stays
        // O(max 255 iterations) rather than O(2 billion) for full int range.
        Strategy<MsSourceCoord> strategy = new MsSourceCoordStrategyProvider().Create();
        ConjectureSettings settings = new() { MaxExamples = 100, Seed = 1UL, SaveExamples = false };

        var result = await TestRunner.Run(settings, data =>
        {
            var c = strategy.Generate(data);
            if (c.X > 5) { throw new Exception("X too large"); }
        });

        Assert.IsFalse(result.Passed);
        Assert.IsNotNull(result.Counterexample);
        var shrunk = strategy.Generate(ConjectureData.ForRecord(result.Counterexample!));
        Assert.IsTrue(shrunk.X > 5, $"Shrunk {shrunk} does not trigger the failure condition");
    }

    [TestMethod]
    public async Task GeneratedGenerateStrategy_FailureMessage_ContainsParamNameAndSeed()
    {
        // byte fields avoid the O(2^32) RedistributionPass issue with full int range.
        ConjectureSettings settings = new() { MaxExamples = 100, Seed = 3UL, SaveExamples = false };
        var parameters = Params(nameof(MsSourceCoordMethod));

        var result = await TestRunner.Run(settings, data =>
        {
            var args = SharedParameterStrategyResolver.Resolve(parameters, data);
            var c = (MsSourceCoord)args[0];
            if (c.X > 5) { throw new Exception("X too large"); }
        });

        Assert.IsFalse(result.Passed);
        var message = TestCaseHelper.BuildFailureMessage(result, parameters);
        Assert.IsTrue(message.Contains("c ="), $"Expected 'c =' in: {message}");
        Assert.IsTrue(message.Contains("Reproduce with: [PropertyTest(Seed = 0x3)]"), $"Expected seed line in: {message}");
    }

    // ── Nested [GenerateStrategy] works ─────────────────────────────────────────────────

#pragma warning disable IDE0060
    [PropertyTest(MaxExamples = 50, Seed = 2UL)]
    public void NestedGenerateStrategyRecord_Property_RunsAndPasses(MsSourceEvent e) { }
#pragma warning restore IDE0060

    [TestMethod]
    public async Task NestedGenerateStrategyRecord_PassingProperty_GeneratesValidValues()
    {
        ConjectureSettings settings = new() { MaxExamples = 30, Seed = 5UL };
        var parameters = Params(nameof(MsSourceEventMethod));

        var result = await TestRunner.Run(settings, data =>
        {
            var args = SharedParameterStrategyResolver.Resolve(parameters, data);
            var e = (MsSourceEvent)args[0];
            if (e.Tag is null) { throw new Exception("Tag must not be null"); }
        });

        Assert.IsTrue(result.Passed);
    }

    // ── Auto-discovery: no explicit [From<T>] needed ─────────────────────────────

    [TestMethod]
    public async Task AutoDiscovery_WithoutExplicitFrom_ResolvesGeneratedProvider()
    {
        ConjectureSettings settings = new() { MaxExamples = 50, Seed = 10UL };
        var parameters = Params(nameof(MsSourcePointMethod));

        var result = await TestRunner.Run(settings, data =>
        {
            var args = SharedParameterStrategyResolver.Resolve(parameters, data);
            Assert.IsInstanceOfType<MsSourcePoint>(args[0]);
        });

        Assert.IsTrue(result.Passed);
    }

    [TestMethod]
    public async Task AutoDiscovery_ValuesAreDeterministicAcrossReplays()
    {
        var parameters = Params(nameof(MsSourcePointMethod));

        MsSourcePoint First()
        {
            var data = ConjectureData.ForGeneration(new SplittableRandom(7UL));
            var args = SharedParameterStrategyResolver.Resolve(parameters, data);
            return (MsSourcePoint)args[0];
        }

        var p1 = First();
        var p2 = First();
        Assert.AreEqual(p1, p2);
    }
}