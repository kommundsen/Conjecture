// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

namespace Conjecture.Internal;

/// <summary>Lowers nodes that have the same value together, for bugs that need two equal values.</summary>
internal sealed class EqualValuesPass : IShrinkPass
{
    public string PassName => "equal_values";

    public async ValueTask<bool> TryReduce(ShrinkState state)
    {
        var progress = false;
        HashSet<(IRNodeKind Kind, ulong Value)> seen = [];
        HashSet<(IRNodeKind Kind, ulong Value, ulong Min, ulong Max)> seenWithLimits = [];
        for (var i = 0; i < state.Nodes.Count; i++)
        {
            var node = state.Nodes[i];
            if (!node.IsIntegerLike || node.Value == node.Min)
            {
                continue;
            }

            if (seen.Add((node.Kind, node.Value)))
            {
                progress |= await TryLower(state, i, other => other.Kind == node.Kind && other.Value == node.Value);
            }

            // The size of a list can happen to be equal to its elements.
            if (i < state.Nodes.Count && seenWithLimits.Add((node.Kind, node.Value, node.Min, node.Max)))
            {
                progress |= await TryLower(
                    state, i, other => other.Kind == node.Kind && other.Value == node.Value && other.Min == node.Min && other.Max == node.Max);
            }
        }

        return progress;
    }

    private static async ValueTask<bool> TryLower(ShrinkState state, int first, Func<IRNode, bool> isEqual)
    {
        int[] equal = [.. Enumerable.Range(first, state.Nodes.Count - first).Where(i => isEqual(state.Nodes[i]))];
        if (equal.Length < 2)
        {
            return false;
        }

        var progress = await ShrinkHelper.Lower(state, equal, 2);
        if (equal[^1] < state.Nodes.Count)
        {
            progress |= await ShrinkHelper.Lower(state, equal, 1);
        }

        return progress;
    }
}