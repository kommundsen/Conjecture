// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

namespace Conjecture.Internal;

/// <summary>
/// Lowers the number of rounds of two loops that come after each other, and removes the values of the same round from both. An example
/// is a strategy that draws the sizes of all boxes first, and then what is in each.
/// </summary>
internal sealed class DeleteFromLoopsPass : IShrinkPass
{
    /// <summary>How many values a loop can draw in a round.</summary>
    private const int MostInRound = 3;

    /// <summary>A number counts from the smallest one that its strategy can make, and nobody knows here which that is.</summary>
    private const int MostSmallest = 2;

    public string PassName => "delete_from_loops";

    public async ValueTask<bool> TryReduce(ShrinkState state)
    {
        if (state.Nodes.Count > ShrinkHelper.Large)
        {
            return false;
        }

        var progress = false;
        for (var i = 0; i < state.Nodes.Count; i++)
        {
            while (i < state.Nodes.Count && await TryDelete(state, i))
            {
                progress = true;
            }
        }

        return progress;
    }

    private async ValueTask<bool> TryDelete(ShrinkState state, int index)
    {
        var nodes = state.Nodes;
        var number = nodes[index];
        if (number.Kind != IRNodeKind.Integer || number.Value <= number.Min)
        {
            return false;
        }

        var starts = FindValues(state, index + 1);

        // The first loop can be a list.
        if (state.Collections.FirstOrDefault(collection => collection.SizeNode == index) is { Starts: { } elements })
        {
            var next = starts.IndexOf(elements[^1]);
            return next >= 0 && elements.Length > 1 && await TryRounds(state, index, elements, starts[next..]);
        }

        // Most numbers decide nothing, and this costs one call for each of them.
        if (number.Value > (ulong)starts.Count)
        {
            return false;
        }

        var used = await state.FindUsedNodes(ShrinkHelper.Replace(nodes, index, number.WithValue(number.Value - 1)), PassName);
        if (used is null)
        {
            return !ReferenceEquals(state.Nodes, nodes);
        }

        if (used.Count >= nodes.Count)
        {
            return false;
        }

        for (var smallest = 0; smallest <= MostSmallest; smallest++)
        {
            var rounds = (int)number.Value + smallest;
            for (var inFirst = 1; inFirst <= MostInRound && rounds * inFirst < starts.Count; inFirst++)
            {
                int[] first = [.. Enumerable.Range(0, rounds + 1).Select(round => starts[round * inFirst])];
                if (IsLoop(state, first) && await TryRounds(state, index, first, starts[(rounds * inFirst)..]))
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>Tries to remove each round.</summary>
    /// <param name="state">The example.</param>
    /// <param name="index">The node with the number of rounds.</param>
    /// <param name="first">Where each round of the first loop starts, and where the last one ends.</param>
    /// <param name="rest">Where the values after the first loop start, and where the last one ends.</param>
    private static async ValueTask<bool> TryRounds(ShrinkState state, int index, int[] first, List<int> rest)
    {
        var nodes = state.Nodes;
        var rounds = first.Length - 1;
        for (var inSecond = 1; inSecond <= MostInRound && rounds * inSecond < rest.Count; inSecond++)
        {
            int[] second = [.. Enumerable.Range(0, rounds + 1).Select(round => rest[round * inSecond])];
            if (!IsLoop(state, second))
            {
                continue;
            }

            for (var round = 0; round < rounds; round++)
            {
                var lowered = ShrinkHelper.Replace(nodes, index, nodes[index].WithValue(nodes[index].Value - 1));
                if (await state.TryUpdate([
                    .. lowered[..first[round]], .. lowered[first[round + 1]..second[round]], .. lowered[second[round + 1]..]]))
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>Whether every round starts with the same kind of value.</summary>
    private static bool IsLoop(ShrinkState state, int[] starts)
    {
        return starts.SkipLast(1).All(start => state.Nodes[start].Kind == state.Nodes[starts[0]].Kind);
    }

    /// <summary>Where each value from <paramref name="from"/> on starts, and where the last one ends. A string or list is one value.</summary>
    private static List<int> FindValues(ShrinkState state, int from)
    {
        var ends = state.Collections.ToLookup(static collection => collection.SizeNode, static collection => collection.End);
        List<int> starts = [];
        var at = from;
        while (at < state.Nodes.Count)
        {
            starts.Add(at);
            var node = state.Nodes[at];
            at = node.Kind == IRNodeKind.StringLength ? at + 1 + (int)node.Value
                : ends.Contains(at) ? ends[at].First()
                : at + 1;
        }

        starts.Add(Math.Min(at, state.Nodes.Count));
        return starts;
    }
}