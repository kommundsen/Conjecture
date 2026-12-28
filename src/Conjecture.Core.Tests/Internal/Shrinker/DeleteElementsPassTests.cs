// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using Conjecture;
using Conjecture.Internal;

namespace Conjecture.Core.Tests.Internal.Shrinker;

public class DeleteElementsPassTests
{
    private int calls;

    private async Task<(ShrinkState State, bool Progress)> Shrink<T>(Strategy<T> strategy, IRNode[] nodes, Func<T, bool> fails)
    {
        ShrinkState state = new(nodes, candidate =>
        {
            calls++;
            var data = ConjectureData.ForShrinking(candidate);
            try
            {
                var status = fails(strategy.Generate(data)) ? Status.Interesting : Status.Valid;
                return new ValueTask<ShrinkAttempt>(new ShrinkAttempt(status, data.IRNodes, data.Collections));
            }
            catch (InvalidOperationException)
            {
                return new ValueTask<ShrinkAttempt>(new ShrinkAttempt(data.Status, candidate, []));
            }
        });
        await state.FindCollections();
        return (state, await new DeleteElementsPass().TryReduce(state));
    }

    private static IRNode[] Draw<T>(Strategy<T> strategy, Func<T, bool> fits)
    {
        for (var seed = 0UL; ; seed++)
        {
            var data = ConjectureData.ForGeneration(new SplittableRandom(seed));
            if (fits(strategy.Generate(data)))
            {
                return [.. data.IRNodes];
            }
        }
    }

    private static T Replay<T>(Strategy<T> strategy, ShrinkState state)
    {
        return strategy.Generate(ConjectureData.ForRecord(state.Nodes));
    }

    [Fact]
    public async Task TryReduce_OneElementMatters_KeepsOnlyThat()
    {
        var lists = Strategy.Lists(Strategy.Integers(0, 1_000_000));
        var nodes = Draw(lists, list => list.Count == 100);
        var needed = lists.Generate(ConjectureData.ForRecord(nodes))[40];

        (var state, var progress) = await Shrink(lists, nodes, list => list.Contains(needed));

        Assert.True(progress);
        Assert.Equal([needed], Replay(lists, state));
        Assert.InRange(calls, 1, 40);
    }

    [Fact]
    public async Task TryReduce_MinimumSize_IsKept()
    {
        var lists = Strategy.Lists(Strategy.Integers<int>(), minSize: 3, maxSize: 10);

        (var state, _) = await Shrink(lists, Draw(lists, list => list.Count == 10), static _ => true);

        Assert.Equal(3, Replay(lists, state).Count);
    }

    [Fact]
    public async Task TryReduce_NestedLists_ShrinksBothLevels()
    {
        var lists = Strategy.Lists(Strategy.Lists(Strategy.Integers(1, 1000), maxSize: 8), maxSize: 8);
        static bool HasFullList(List<List<int>> list) => list.Any(inner => inner.Count >= 3);

        (var state, _) = await Shrink(lists, Draw(lists, list => list.Count > 3 && HasFullList(list)), HasFullList);

        Assert.Equal(3, Assert.Single(Replay(lists, state)).Count);
    }

    [Fact]
    public async Task TryReduce_EqualStrings_ShrinkTogether()
    {
        var pairs = Strategy.Tuples(Strategy.Strings(), Strategy.Strings());
        var text = Draw(Strategy.Strings(), static value => value.Length == 9);

        (var state, _) = await Shrink(pairs, [.. text, .. text], static pair => pair.Item1 == pair.Item2 && pair.Item1.Length > 1);

        Assert.Equal(2, Replay(pairs, state).Item1.Length);
    }

    [Fact]
    public async Task TryReduce_SizeFromANumberDrawnBefore_LowersThatNumber()
    {
        var lists = Strategy.Integers(0, 50).SelectMany(count => Strategy.Lists(Strategy.Integers(0, 1_000_000), minSize: count, maxSize: count));
        var nodes = Draw(lists, static list => list.Count > 20);
        var needed = lists.Generate(ConjectureData.ForRecord(nodes))[10];

        (var state, _) = await Shrink(lists, nodes, list => list.Contains(needed));

        Assert.Equal([needed], Replay(lists, state));
    }

    [Fact]
    public async Task TryReduce_ElementsBeforeLinkedOnes_KeepsTheLinks()
    {
        var pairs = Strategy.Compose(static ctx =>
        {
            var items = ctx.Generate(Strategy.Lists(Strategy.Integers(0, 1_000_000), distinctBy: static n => n, minSize: 1));
            return (Items: items, Links: ctx.Generate(Strategy.Lists(Strategy.ElementOf(items))));
        });
        var nodes = Draw(pairs, static p => p.Items.Count > 40 && p.Links.Distinct().Count() > 20);
        (_, var links) = pairs.Generate(ConjectureData.ForRecord(nodes));
        List<int> needed = [.. links.Distinct().Take(3)];

        (var state, _) = await Shrink(pairs, nodes, p => needed.TrueForAll(p.Links.Contains));

        Assert.Equal(needed.Order(), Replay(pairs, state).Items.Order());
    }
}
