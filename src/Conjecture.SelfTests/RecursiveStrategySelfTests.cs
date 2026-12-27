// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using Conjecture;
using Conjecture.Internal;

using Xunit;

namespace Conjecture.SelfTests;

public class RecursiveStrategySelfTests
{
    // Value equals depth of recursion: 0 = base case, n = n levels deep.
    // Strategy.Constant(0) as base case ensures the only way to get a value > 0 is
    // through actual recursive expansion, so the generated int directly tracks depth.
    private static readonly Strategy<int> DepthCountingStrategy = Strategy.Recursive<int>(
        Strategy.Constant(0),
        self => Strategy.OneOf(
            Strategy.Constant(0),
            self.Select(n => n + 1)),
        maxDepth: 5);

    private static int ReplayDepth(IReadOnlyList<IRNode> nodes)
    {
        var depth = 0;
        SelfTestHelpers.Replay(nodes, data => depth = DepthCountingStrategy.Generate(data));
        return depth;
    }

    [PropertyTest]
    public async Task RecursiveStrategy_SameIRNodes_ProduceSameValue()
    {
        ConjectureSettings settings = new() { Seed = 7UL, MaxExamples = 50, SaveExamples = false };

        var result = await TestRunner.Run(settings, data =>
        {
            _ = DepthCountingStrategy.Generate(data);
            throw new InvalidOperationException("capture");
        });

        Assert.False(result.Passed);
        var nodes = result.Counterexample!;

        var first = ReplayDepth(nodes);
        var second = ReplayDepth(nodes);
        Assert.Equal(first, second);
    }

    [PropertyTest]
    public async Task RecursiveStrategy_ShrunkValue_HasDepthAtMostOriginal()
    {
        ConjectureSettings settings = new() { Seed = 42UL, MaxExamples = 50, SaveExamples = false };

        var result = await TestRunner.Run(settings, data =>
        {
            var depth = DepthCountingStrategy.Generate(data);
            if (depth > 0)
            {
                throw new InvalidOperationException($"depth {depth} > 0");
            }
        });

        Assert.False(result.Passed);
        var originalDepth = ReplayDepth(result.OriginalCounterexample!);
        var shrunkDepth = ReplayDepth(result.Counterexample!);
        Assert.True(shrunkDepth <= originalDepth,
            $"Shrunk depth {shrunkDepth} exceeded original depth {originalDepth}");
    }
}