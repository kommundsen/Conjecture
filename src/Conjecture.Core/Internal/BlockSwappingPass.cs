// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

// Derived from the Python Hypothesis library.
// Original copyright: Copyright (c) 2013-present, David R. MacIver and contributors.

namespace Conjecture.Internal;

/// <summary>Puts neighbours of the same kind in order, with the simplest first.</summary>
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
        if (a.Kind != b.Kind || a.Value <= b.Value)
        {
            return false;
        }

        IRNode[] candidate = [.. state.Nodes];
        candidate[index] = b;
        candidate[index + 1] = a;
        return await state.TryUpdate(candidate);
    }
}