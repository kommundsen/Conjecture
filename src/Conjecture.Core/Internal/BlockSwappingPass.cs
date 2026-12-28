// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

// Derived from the Python Hypothesis library.
// Original copyright: Copyright (c) 2013-present, David R. MacIver and contributors.

namespace Conjecture.Internal;

/// <summary>
/// Puts neighbours of the same kind in order, with the simplest first. Neighbours are nodes next to each other, and the same number
/// in two elements next to each other, such as the ids of two records.
/// </summary>
internal sealed class BlockSwappingPass : IShrinkPass
{
    public string PassName => "block_swapping";

    public async ValueTask<bool> TryReduce(ShrinkState state)
    {
        var progress = false;
        for (var start = 0; start < state.Nodes.Count;)
        {
            // Swapping one pair at a time takes too long for hundreds of nodes.
            var length = RunLength(state.Nodes, start);
            for (var size = length; size > 2; size /= 2)
            {
                for (var i = start; i < start + length; i += size)
                {
                    progress |= await TrySort(state, i, Math.Min(size, start + length - i));
                }
            }

            start += length;
        }

        for (var i = 1; i < state.Nodes.Count; i++)
        {
            for (var j = i; j > 0 && await TrySwap(state, j - 1); j--)
            {
                progress = true;
            }
        }

        for (var i = 0; i < state.Collections.Count; i++)
        {
            for (var element = 1; i < state.Collections.Count && element < state.Collections[i].Count; element++)
            {
                for (var offset = 0; await TrySwapNumbers(state, i, element, offset) is { } swapped; offset++)
                {
                    progress |= swapped;
                }
            }
        }

        return progress;
    }

    /// <summary>
    /// Swaps the number at <paramref name="offset"/> in an element with the one in the element before it, and so on to the front.
    /// Returns <see langword="null"/> after the last number.
    /// </summary>
    private static async ValueTask<bool?> TrySwapNumbers(ShrinkState state, int index, int element, int offset)
    {
        var progress = false;
        for (; element > 0; element--)
        {
            // A candidate that was accepted can have other collections than before.
            if (index >= state.Collections.Count || element >= state.Collections[index].Count)
            {
                return null;
            }

            var starts = state.Collections[index].Starts;
            var first = starts[element - 1] + offset;
            var second = starts[element] + offset;
            if (first >= starts[element] || second >= starts[element + 1])
            {
                return progress ? true : null;
            }

            var a = state.Nodes[first];
            var b = state.Nodes[second];
            if (a.Kind != IRNodeKind.Integer || b.Kind != a.Kind || a.Min != b.Min || a.Max != b.Max || a.Value <= b.Value
                || !await TrySwap(state, first, second))
            {
                break;
            }

            progress = true;
        }

        return progress;
    }

    private static int RunLength(IReadOnlyList<IRNode> nodes, int start)
    {
        var end = start + 1;
        while (end < nodes.Count && nodes[end].Kind == nodes[start].Kind)
        {
            end++;
        }

        return end - start;
    }

    private static async ValueTask<bool> TrySort(ShrinkState state, int start, int count)
    {
        // A candidate that was accepted can have fewer nodes than before.
        if (start + count > state.Nodes.Count)
        {
            return false;
        }

        // Copying thousands of nodes for each part that is in order already takes longer than all the rest.
        var isSorted = true;
        for (var i = start + 1; isSorted && i < start + count; i++)
        {
            isSorted = state.Nodes[i - 1].Value <= state.Nodes[i].Value;
        }

        if (isSorted)
        {
            return false;
        }

        IRNode[] candidate = [.. state.Nodes];
        IRNode[] sorted = [.. candidate.Skip(start).Take(count).OrderBy(static node => node.Value)];
        sorted.CopyTo(candidate, start);
        return await state.TryUpdate(candidate);
    }

    private static async ValueTask<bool> TrySwap(ShrinkState state, int index)
    {
        if (index >= state.Nodes.Count - 1)
        {
            return false;
        }

        var a = state.Nodes[index];
        var b = state.Nodes[index + 1];
        return a.Kind == b.Kind && a.Value > b.Value && await TrySwap(state, index, index + 1);
    }

    private static async ValueTask<bool> TrySwap(ShrinkState state, int first, int second)
    {
        IRNode[] candidate = [.. state.Nodes];
        (candidate[first], candidate[second]) = (candidate[second], candidate[first]);
        return await state.TryUpdate(candidate);
    }
}