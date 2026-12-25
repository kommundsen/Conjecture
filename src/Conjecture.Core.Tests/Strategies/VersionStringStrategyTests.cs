// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Text.RegularExpressions;

using Conjecture.Core.Internal;

namespace Conjecture.Core.Tests.Strategies;

public class VersionStringStrategyTests
{
    private static ConjectureData MakeData(ulong seed = 42UL) =>
        ConjectureData.ForGeneration(new SplittableRandom(seed));

    // ── Pattern ──────────────────────────────────────────────────────────────

    [Fact]
    public void VersionStrings_MatchesDotSeparatedThreeComponentPattern()
    {
        var strategy = Strategy.VersionStrings();
        _ = MakeData();

        for (var i = 0; i < 50; i++)
        {
            var value = strategy.Generate(MakeData((ulong)i));
            Assert.Matches(@"^\d+\.\d+\.\d+$", value);
        }
    }

    // ── Bounds ───────────────────────────────────────────────────────────────

    [Fact]
    public void VersionStrings_MajorComponentDoesNotExceedMaxMajor()
    {
        var strategy = Strategy.VersionStrings(maxMajor: 3);

        for (var i = 0; i < 100; i++)
        {
            var value = strategy.Generate(MakeData((ulong)i));
            var major = int.Parse(value.Split('.')[0]);
            Assert.InRange(major, 0, 3);
        }
    }

    [Fact]
    public void VersionStrings_MinorComponentDoesNotExceedMaxMinor()
    {
        var strategy = Strategy.VersionStrings(maxMinor: 5);

        for (var i = 0; i < 100; i++)
        {
            var value = strategy.Generate(MakeData((ulong)i));
            var minor = int.Parse(value.Split('.')[1]);
            Assert.InRange(minor, 0, 5);
        }
    }

    [Fact]
    public void VersionStrings_PatchComponentDoesNotExceedMaxPatch()
    {
        var strategy = Strategy.VersionStrings(maxPatch: 2);

        for (var i = 0; i < 100; i++)
        {
            var value = strategy.Generate(MakeData((ulong)i));
            var patch = int.Parse(value.Split('.')[2]);
            Assert.InRange(patch, 0, 2);
        }
    }

    // ── Minimum value via replay ──────────────────────────────────────────────

    [Fact]
    public void VersionStrings_AllZeroDrawsProducesZeroZeroZero()
    {
        // Build a replay node array that returns 0 for every draw.
        // VersionStringStrategy draws: for each of major/minor/patch:
        //   NextStringLength(0, maxX)  → 1 node
        //   NextStringChar('0','9') × len  → len nodes
        // With length=1 and char='0', each component produces "0".
        // Nodes: [Len(1,0,max), Char('0',ord('0'),ord('9'))] × 3

        List<IRNode> nodes = [];
        for (var i = 0; i < 3; i++)
        {
            nodes.Add(IRNode.ForStringLength(1UL, 0UL, 9UL));
            nodes.Add(IRNode.ForStringChar((ulong)'0', (ulong)'0', (ulong)'9'));
        }

        var strategy = Strategy.VersionStrings();
        var data = ConjectureData.ForRecord(nodes);
        var result = strategy.Generate(data);

        Assert.Equal("0.0.0", result);
    }
}