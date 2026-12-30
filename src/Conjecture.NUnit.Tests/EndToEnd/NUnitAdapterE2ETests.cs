// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using Conjecture.Internal;

using NUnit.Framework;

namespace Conjecture.NUnit.Tests.EndToEnd;

file sealed class BoundedPositiveInts : IStrategyProvider<int>
{
    public Strategy<int> Create()
    {
        return Strategy.Integers<int>(1, 100);
    }
}

/// <summary>
/// End-to-end tests for the NUnit adapter covering the full pipeline:
/// basic [PropertyTest], failing + shrinking, [Example], [From&lt;T&gt;], [FromMethod],
/// async, database round-trip, and settings propagation.
/// </summary>
[TestFixture]
public sealed class NUnitAdapterE2ETests
{
    private string tempDir = null!;

    [SetUp]
    public void SetUp()
    {
        tempDir = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
        Directory.CreateDirectory(tempDir);
    }

    [TearDown]
    public void TearDown()
    {
        try { Directory.Delete(tempDir, recursive: true); }
        catch (IOException) { }
    }

    // ── Helpers for resolver-based tests ────────────────────────────────────────

    private static Strategy<int> EvenPositiveInts()
    {
        return Strategy.Integers<int>(1, 50).Where(n => n % 2 == 0);
    }

    // ── Basic [PropertyTest] ─────────────────────────────────────────────────────────

#pragma warning disable IDE0060
    [PropertyTest(MaxExamples = 20, Seed = 1UL)]
    public void BasicProperty_IntParam_Passes(int x) { }

    [PropertyTest(MaxExamples = 20, Seed = 2UL)]
    public void BasicProperty_BoolParam_Passes(bool b) { }
#pragma warning restore IDE0060

    [Test]
    public async Task BasicProperty_MaxExamples_RunsExactCount()
    {
        var count = 0;
        ConjectureSettings settings = new() { MaxExamples = 13, Seed = 1UL };
        var result = await TestRunner.Run(settings, _ => count++);

        Assert.That(result.Passed, Is.True);
        Assert.That(count, Is.EqualTo(13));
    }

    // ── [Example] ───────────────────────────────────────────────────────────────

#pragma warning disable IDE0060
    [PropertyTest(MaxExamples = 5, Seed = 1UL)]
    [Example(42, true)]
    [Example(0, false)]
    public void ExampleAttribute_ExplicitCasesRunAlongGenerated(int x, bool flag) { }
#pragma warning restore IDE0060

    [Test]
    public async Task ExampleAttribute_ExplicitCountMergesWithGeneratedCount()
    {
        ConjectureSettings settings = new() { MaxExamples = 10, Seed = 1UL };
        var generated = await TestRunner.Run(settings, _ => { });

        var combined = TestRunResult.WithExtraExamples(generated, 3);

        Assert.That(combined.ExampleCount, Is.EqualTo(13));
        Assert.That(combined.Passed, Is.True);
    }

    // ── [From<T>] ───────────────────────────────────────────────────────────────

    [PropertyTest(MaxExamples = 50, Seed = 1UL)]
    public void FromAttribute_BoundedPositiveInts_AllValuesInRange([From<BoundedPositiveInts>] int x)
    {
        Assert.That(x >= 1 && x <= 100, Is.True, $"Expected x in [1, 100], got {x}");
    }

    // ── [FromMethod] ────────────────────────────────────────────────────────────

    [PropertyTest(MaxExamples = 20, Seed = 1UL)]
    public void FromMethodAttribute_EvenPositiveInts_AllValuesEvenAndInRange(
        [FromMethod(nameof(EvenPositiveInts))] int x)
    {
        Assert.That(x >= 1 && x <= 50 && x % 2 == 0, Is.True, $"Expected even in [1,50], got {x}");
    }

    // ── Async ────────────────────────────────────────────────────────────────────

#pragma warning disable IDE0060
    [PropertyTest(MaxExamples = 20, Seed = 1UL)]
    public async Task AsyncProperty_TaskReturn_Passes(int x)
    {
        await Task.Yield();
        _ = x;
    }
#pragma warning restore IDE0060
}