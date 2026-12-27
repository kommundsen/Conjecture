// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using Conjecture.Internal;

namespace Conjecture.Core.Tests.Internal.Shrinker;

public class PeriodLengthPassTests
{
    private const ulong Year = 365UL * TimeSpan.TicksPerDay;

    private static ShrinkState MakeState(IReadOnlyList<IRNode> nodes, Func<IReadOnlyList<IRNode>, bool> fails)
    {
        return new(nodes, candidate => new ValueTask<Status>(fails(candidate) ? Status.Interesting : Status.Valid));
    }

    [Theory]
    [InlineData(1000, 1)]
    [InlineData(1000, 2)]
    [InlineData(Year, TimeSpan.TicksPerSecond)]
    [InlineData(Year, TimeSpan.TicksPerMinute)]
    [InlineData(Year, TimeSpan.TicksPerHour)]
    [InlineData(Year, TimeSpan.TicksPerDay)]
    public async Task TryReduce_StartAtTheEndOfAnotherPeriod_MovesWithIt(ulong lastStart, ulong unit)
    {
        IRNode[] nodes = [IRNode.ForInteger(23, 0, 30), IRNode.ForInteger(23 * unit, 0, lastStart)];
        var state = MakeState(nodes, candidate => candidate[0].Value * unit == candidate[1].Value && candidate[0].Value >= 4);

        Assert.True(await new PeriodLengthPass().TryReduce(state));
        Assert.Equal([4, 4 * unit], state.Nodes.Select(static node => node.Value));
    }

    [Fact]
    public async Task TryReduce_LengthAfterTheStart_MovesTheStart()
    {
        IRNode[] nodes = [IRNode.ForInteger(29, 0, 1000), IRNode.ForInteger(0, 0, 1000), IRNode.ForInteger(9, 0, 30)];
        var state = MakeState(nodes, static candidate => candidate[0].Value == candidate[2].Value + 20);

        Assert.True(await new PeriodLengthPass().TryReduce(state));
        Assert.Equal([20UL, 0UL, 0UL], state.Nodes.Select(static node => node.Value));
    }

    [Fact]
    public async Task TryReduce_SameLimits_DoesNothing()
    {
        IRNode[] nodes = [IRNode.ForInteger(9, 0, 30), IRNode.ForInteger(8, 0, 30)];

        Assert.False(await new PeriodLengthPass().TryReduce(MakeState(nodes, static _ => true)));
    }

    [Fact]
    public async Task TryReduce_FewerNodesAfterwards_Stops()
    {
        IRNode[] nodes = [IRNode.ForInteger(9, 0, 100), IRNode.ForInteger(7, 0, 200), IRNode.ForInteger(5, 0, 300)];
        ShrinkState state = new(nodes, static candidate => new ValueTask<ShrinkAttempt>(new ShrinkAttempt(Status.Interesting, [candidate[0]], [])));

        Assert.True(await new PeriodLengthPass().TryReduce(state));
        Assert.Single(state.Nodes);
    }
}