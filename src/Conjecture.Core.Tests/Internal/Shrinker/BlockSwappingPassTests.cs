// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using Conjecture.Internal;

namespace Conjecture.Core.Tests.Internal.Shrinker;

public class BlockSwappingPassTests
{
    private static ShrinkState MakeState(
        IReadOnlyList<IRNode> nodes,
        Func<IReadOnlyList<IRNode>, Status> isInteresting)
    {
        return new(nodes, n => new ValueTask<Status>(isInteresting(n)));
    }

    private static IRNode Int(ulong v)
    {
        return IRNode.ForInteger(v, 0, 10);
    }

    [Fact]
    public async Task TryReduce_SwapsAdjacentIntegerNodes_WhenSwapIsInteresting()
    {
        // [5, 3] → try [3, 5]; predicate accepts any ordering so the swap succeeds.
        IRNode[] nodes = [Int(5), Int(3)];
        static Status AlwaysInteresting(IReadOnlyList<IRNode> _) => Status.Interesting;
        var state = MakeState(nodes, AlwaysInteresting);
        BlockSwappingPass pass = new();

        var progress = await pass.TryReduce(state);

        Assert.True(progress);
        Assert.Equal(2, state.Nodes.Count);
        Assert.True(state.Nodes[0].Value <= state.Nodes[1].Value,
            "Nodes should be in non-decreasing order after swap.");
    }

    [Fact]
    public async Task TryReduce_Noop_WhenNodesAlreadyInAscendingOrder()
    {
        IRNode[] nodes = [Int(1), Int(2), Int(3)];
        static Status AlwaysInteresting(IReadOnlyList<IRNode> _) => Status.Interesting;
        var state = MakeState(nodes, AlwaysInteresting);
        BlockSwappingPass pass = new();

        var progress = await pass.TryReduce(state);

        Assert.False(progress);
    }

    [Fact]
    public async Task TryReduce_PreservesInterestingStatusAfterSwap()
    {
        // Predicate: interesting only when first node value ≤ second node value.
        IRNode[] nodes = [Int(7), Int(2)];
        static Status InterestingWhenSorted(IReadOnlyList<IRNode> ns) =>
            ns.Count == 2 && ns[0].Value <= ns[1].Value ? Status.Interesting : Status.Valid;
        var state = MakeState(nodes, InterestingWhenSorted);
        BlockSwappingPass pass = new();

        var progress = await pass.TryReduce(state);

        Assert.True(progress);
        Assert.Equal(2UL, state.Nodes[0].Value);
        Assert.Equal(7UL, state.Nodes[1].Value);
    }

    [Fact]
    public async Task TryReduce_DoesNotSwap_IntegerAndBooleanNodes()
    {
        // Integer(5) adjacent to Boolean(0): different kinds — must not be swapped.
        IRNode[] nodes = [Int(5), IRNode.ForBoolean(false)];
        static Status AlwaysInteresting(IReadOnlyList<IRNode> _) => Status.Interesting;
        var state = MakeState(nodes, AlwaysInteresting);
        BlockSwappingPass pass = new();

        var progress = await pass.TryReduce(state);

        Assert.False(progress);
    }

    [Fact]
    public async Task TryReduce_DoesNotSwap_IntegerAndFloat64Nodes()
    {
        // Integer(5) adjacent to Float64(3): different kinds — must not be swapped.
        IRNode[] nodes = [Int(5), IRNode.ForFloat64(3, 0, 10)];
        static Status AlwaysInteresting(IReadOnlyList<IRNode> _) => Status.Interesting;
        var state = MakeState(nodes, AlwaysInteresting);
        BlockSwappingPass pass = new();

        var progress = await pass.TryReduce(state);

        Assert.False(progress);
    }

    [Fact]
    public async Task TryReduce_ManyNodes_SortsThemInOneCall()
    {
        var calls = 0;
        IRNode[] nodes = [.. Enumerable.Range(0, 200).Select(static i => IRNode.ForInteger((ulong)(i * 7 % 200), 0, 200))];
        var state = MakeState(nodes, _ =>
        {
            calls++;
            return Status.Interesting;
        });

        Assert.True(await new BlockSwappingPass().TryReduce(state));

        Assert.Equal(Enumerable.Range(0, 200).Select(static i => (ulong)i), state.Nodes.Select(static n => n.Value));
        Assert.Equal(1, calls);
    }

    [Fact]
    public async Task TryReduce_SameNumberInNeighbourElements_PutsTheSmallestFirst()
    {
        IRNode[] nodes = [IRNode.ForInteger(3, 0, 5), Int(9), IRNode.ForInteger(1, 0, 1), Int(4), IRNode.ForInteger(0, 0, 1), Int(1), IRNode.ForInteger(1, 0, 1)];
        ulong[] others = [1, 0, 1];

        // The others have to stay, so that swapping nodes next to each other isn't enough.
        ShrinkState state = new(nodes, candidate => new ValueTask<ShrinkAttempt>(new ShrinkAttempt(
            others.SequenceEqual([candidate[2].Value, candidate[4].Value, candidate[6].Value]) ? Status.Interesting : Status.Valid,
            candidate,
            [new(0, [1, 3, 5, 7])])));
        await state.FindCollections();

        Assert.True(await new BlockSwappingPass().TryReduce(state));
        Assert.Equal([1UL, 4UL, 9UL], [state.Nodes[1].Value, state.Nodes[3].Value, state.Nodes[5].Value]);
    }
}
