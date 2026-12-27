// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using Conjecture.Internal;

namespace Conjecture.Core.Tests.Internal.Shrinker;

public class EqualValuesPassTests
{
    private static ShrinkState MakeState(IReadOnlyList<IRNode> nodes, Func<IReadOnlyList<IRNode>, bool> fails)
    {
        return new(nodes, candidate => new ValueTask<Status>(fails(candidate) ? Status.Interesting : Status.Valid));
    }

    [Fact]
    public async Task TryReduce_ValuesThatMustStayEqual_AreLoweredTogether()
    {
        IRNode[] nodes = [IRNode.ForInteger(900, 0, 1000), IRNode.ForBoolean(true), IRNode.ForInteger(900, 0, 1000)];
        var state = MakeState(nodes, static candidate => candidate[0].Value == candidate[2].Value && candidate[0].Value >= 21);

        Assert.True(await new EqualValuesPass().TryReduce(state));
        Assert.Equal(21UL, state.Nodes[0].Value);
        Assert.Equal(21UL, state.Nodes[2].Value);
    }

    [Fact]
    public async Task TryReduce_DifferentMinimums_StaysWithinBoth()
    {
        IRNode[] nodes = [IRNode.ForInteger(90, 0, 100), IRNode.ForInteger(90, 40, 100)];
        var state = MakeState(nodes, static candidate => candidate[0].Value == candidate[1].Value);

        Assert.True(await new EqualValuesPass().TryReduce(state));
        Assert.Equal(40UL, state.Nodes[0].Value);
    }

    [Fact]
    public async Task TryReduce_NoEqualValues_DoesNothing()
    {
        var state = MakeState([IRNode.ForInteger(5, 0, 10), IRNode.ForInteger(6, 0, 10)], static _ => true);

        Assert.False(await new EqualValuesPass().TryReduce(state));
    }

    [Fact]
    public async Task TryReduce_SizeEqualToTheElements_LowersOnlyTheElements()
    {
        IRNode[] nodes = [IRNode.ForInteger(2, 0, 100), IRNode.ForInteger(2, 0, 1000), IRNode.ForInteger(2, 0, 1000)];
        var state = MakeState(nodes, static candidate => candidate[0].Value == 2 && candidate[1].Value == candidate[2].Value);

        Assert.True(await new EqualValuesPass().TryReduce(state));
        Assert.Equal([2UL, 0UL, 0UL], state.Nodes.Select(static node => node.Value));
    }
}