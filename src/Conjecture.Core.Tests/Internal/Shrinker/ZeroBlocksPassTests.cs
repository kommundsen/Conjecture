// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using Conjecture.Internal;

namespace Conjecture.Core.Tests.Internal.Shrinker;

public class ZeroBlocksPassTests
{
    private static ShrinkState MakeState(
        IReadOnlyList<IRNode> nodes,
        Func<IReadOnlyList<IRNode>, Status> isInteresting)
    {
        return new(nodes, n => new ValueTask<Status>(isInteresting(n)));
    }

    // Always interesting — any buffer satisfies the predicate.
    private static Status AlwaysInteresting(IReadOnlyList<IRNode> _)
    {
        return Status.Interesting;
    }

    [Fact]
    public async Task TryReduce_IntegerNodeAboveMin_ZeroesNodeAndReturnsTrue()
    {
        // Node with value 42, min 0 — zeroing to min should succeed.
        IRNode[] nodes = [IRNode.ForInteger(42, 0, 100)];
        var state = MakeState(nodes, AlwaysInteresting);
        ZeroBlocksPass pass = new();

        var progress = await pass.TryReduce(state);

        Assert.True(progress);
        Assert.Equal(0UL, state.Nodes[0].Value);
    }

    [Fact]
    public async Task TryReduce_IntegerNodeAtMin_SkipsNodeAndReturnsFalse()
    {
        // Node already at minimum — nothing to zero, no progress.
        IRNode[] nodes = [IRNode.ForInteger(0, 0, 100)];
        var state = MakeState(nodes, AlwaysInteresting);
        ZeroBlocksPass pass = new();

        var progress = await pass.TryReduce(state);

        Assert.False(progress);
        Assert.Equal(0UL, state.Nodes[0].Value);
    }

    [Fact]
    public async Task TryReduce_ZeroingNotInteresting_ReturnsFalse()
    {
        // Predicate only accepts original value — zeroing would break it, so no progress.
        IRNode[] nodes = [IRNode.ForInteger(99, 0, 100)];
        static Status OnlyOriginal(IReadOnlyList<IRNode> ns) =>
            ns[0].Value == 99 ? Status.Interesting : Status.Valid;
        var state = MakeState(nodes, OnlyOriginal);
        ZeroBlocksPass pass = new();

        var progress = await pass.TryReduce(state);

        Assert.False(progress);
        Assert.Equal(99UL, state.Nodes[0].Value); // unchanged
    }

    [Fact]
    public async Task TryReduce_MultipleNodes_ZeroesFirstReducibleNode()
    {
        // First node already at min; second node can be zeroed.
        IRNode[] nodes =
        [
            IRNode.ForInteger(0, 0, 10),   // already at min
            IRNode.ForInteger(7, 0, 10),   // can be zeroed
        ];
        var state = MakeState(nodes, AlwaysInteresting);
        ZeroBlocksPass pass = new();

        var progress = await pass.TryReduce(state);

        Assert.True(progress);
        Assert.Equal(0UL, state.Nodes[0].Value); // unchanged
        Assert.Equal(0UL, state.Nodes[1].Value); // zeroed
    }

    [Fact]
    public async Task TryReduce_NodesWithoutSmallerValue_IgnoredReturnsFalse()
    {
        IRNode[] nodes = [IRNode.ForInteger(0, 0, 5), IRNode.ForCommandStart()];
        var state = MakeState(nodes, AlwaysInteresting);
        ZeroBlocksPass pass = new();

        var progress = await pass.TryReduce(state);

        Assert.False(progress);
    }

    [Fact]
    public async Task TryReduce_True_BecomesFalse()
    {
        var state = MakeState([IRNode.ForBoolean(true)], AlwaysInteresting);

        Assert.True(await new ZeroBlocksPass().TryReduce(state));
        Assert.Equal(IRNodeKind.Boolean, state.Nodes[0].Kind);
        Assert.Equal(0UL, state.Nodes[0].Value);
    }

    [Fact]
    public async Task TryReduce_OnlyOneNodeMatters_ZeroesTheOthersInFewCalls()
    {
        var calls = 0;
        IRNode[] nodes = [.. Enumerable.Range(0, 128).Select(_ => IRNode.ForInteger(7, 0, 10))];
        var state = MakeState(nodes, candidate =>
        {
            calls++;
            return candidate[50].Value == 7 ? Status.Interesting : Status.Valid;
        });

        Assert.True(await new ZeroBlocksPass().TryReduce(state));
        Assert.Equal(7, state.Nodes.Sum(node => (int)node.Value));
        Assert.InRange(calls, 1, 20);
    }

    [Fact]
    public async Task TryReduce_IntegerNodeWithNonZeroMin_ZeroesToMin()
    {
        // Min is 5, value is 50 — "zeroing" means reducing to Min, not literally 0.
        IRNode[] nodes = [IRNode.ForInteger(50, 5, 100)];
        var state = MakeState(nodes, AlwaysInteresting);
        ZeroBlocksPass pass = new();

        var progress = await pass.TryReduce(state);

        Assert.True(progress);
        Assert.Equal(5UL, state.Nodes[0].Value);
    }
}