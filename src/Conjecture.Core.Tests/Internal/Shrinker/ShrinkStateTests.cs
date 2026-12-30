// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using Conjecture.Internal;

namespace Conjecture.Core.Tests.Internal.Shrinker;

public class ShrinkStateTests
{
    private static IRNode Int(ulong value)
    {
        return IRNode.ForInteger(value, 0, 100);
    }

    [Fact]
    public async Task TryUpdate_SameCandidateTwice_RunsItOnce()
    {
        var calls = 0;
        ShrinkState state = new([Int(5)], _ =>
        {
            calls++;
            return new ValueTask<Status>(Status.Valid);
        });

        Assert.False(await state.TryUpdate([Int(4)]));
        Assert.False(await state.TryUpdate([Int(4)]));
        Assert.False(await state.TryUpdate([Int(3)]));
        Assert.Equal(2, calls);
    }

    [Fact]
    public async Task TryUpdate_CurrentNodes_IsNoProgress()
    {
        ShrinkState state = new([Int(5)], static _ => new ValueTask<Status>(Status.Interesting));

        Assert.False(await state.TryUpdate([Int(5)]));
        Assert.True(await state.TryUpdate([Int(4)]));
        Assert.False(await state.TryUpdate([Int(4)]));
        Assert.Equal(1, state.ShrinkCount);
    }

    [Fact]
    public async Task TryUpdate_KeepsTheNodesThatTheTestUsed()
    {
        ShrinkState state = new(
            [Int(5), Int(6)],
            static candidate => new ValueTask<ShrinkAttempt>(new ShrinkAttempt(Status.Interesting, [candidate[0]], [])));

        Assert.True(await state.TryUpdate([Int(4), Int(6)]));
        Assert.Equal(4UL, Assert.Single(state.Nodes).Value);
    }

    [Fact]
    public async Task FindUsedNodes_StillInteresting_KeepsTheSmallerExample()
    {
        ShrinkState state = new([Int(5)], static candidate => new ValueTask<Status>(candidate[0].Value >= 4 ? Status.Interesting : Status.Valid));

        Assert.Null(await state.FindUsedNodes([Int(4)], "pass"));
        Assert.Equal(4UL, Assert.Single(state.Nodes).Value);
        Assert.Equal(1, state.ShrinkCount);
        Assert.NotNull(await state.FindUsedNodes([Int(3)], "pass"));
        Assert.Equal(4UL, Assert.Single(state.Nodes).Value);
    }

    [Fact]
    public void Hash_DependsOnKindAndValue()
    {
        UInt128[] hashes =
        [
            ShrinkHelper.Hash([]),
            ShrinkHelper.Hash([Int(1)]),
            ShrinkHelper.Hash([Int(0)]),
            ShrinkHelper.Hash([Int(0), Int(0)]),
            ShrinkHelper.Hash([Int(0), Int(1)]),
            ShrinkHelper.Hash([Int(1), Int(0)]),
            ShrinkHelper.Hash([IRNode.ForBoolean(true)]),
        ];

        Assert.Equal(hashes.Length, hashes.Distinct().Count());
        Assert.Equal(ShrinkHelper.Hash([Int(1)]), ShrinkHelper.Hash([IRNode.ForInteger(1, 0, 5)]));
    }
}