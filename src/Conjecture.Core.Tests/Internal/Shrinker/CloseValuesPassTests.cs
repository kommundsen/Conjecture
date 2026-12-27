// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using Conjecture.Internal;

namespace Conjecture.Core.Tests.Internal.Shrinker;

public class CloseValuesPassTests
{
    private static ShrinkState MakeState(IReadOnlyList<IRNode> nodes, Func<IReadOnlyList<IRNode>, bool> fails)
    {
        return new(nodes, candidate => new ValueTask<Status>(fails(candidate) ? Status.Interesting : Status.Valid));
    }

    [Theory]
    [InlineData(907, 900, 57, 50)]
    [InlineData(900, 907, 50, 57)]
    public async Task TryReduce_ValuesThatMustStayClose_AreLoweredTogether(ulong first, ulong second, ulong expectedFirst, ulong expectedSecond)
    {
        IRNode[] nodes = [IRNode.ForInteger(first, 0, 1000), IRNode.ForInteger(3, 0, 30), IRNode.ForInteger(second, 0, 1000)];
        var state = MakeState(nodes, candidate => candidate[0].Value - candidate[2].Value == first - second && candidate[0].Value >= 50 && candidate[2].Value >= 50);

        Assert.True(await new CloseValuesPass().TryReduce(state));
        Assert.Equal([expectedFirst, 3UL, expectedSecond], state.Nodes.Select(static node => node.Value));
    }

    [Fact]
    public async Task TryReduce_OtherLimits_DoesNothing()
    {
        IRNode[] nodes = [IRNode.ForInteger(9, 0, 1000), IRNode.ForInteger(8, 0, 30)];

        Assert.False(await new CloseValuesPass().TryReduce(MakeState(nodes, static _ => true)));
    }

    [Fact]
    public async Task TryReduce_FewerNodesAfterwards_Stops()
    {
        IRNode[] nodes = [IRNode.ForInteger(9, 0, 100), IRNode.ForInteger(7, 0, 100), IRNode.ForInteger(5, 0, 100)];
        ShrinkState state = new(nodes, static candidate => new ValueTask<ShrinkAttempt>(new ShrinkAttempt(Status.Interesting, [candidate[0]], [])));

        Assert.True(await new CloseValuesPass().TryReduce(state));
        Assert.Single(state.Nodes);
    }
}