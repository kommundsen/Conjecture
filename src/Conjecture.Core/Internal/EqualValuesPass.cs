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
        for (var i = 0; i < state.Nodes.Count; i++)
        {
            var node = state.Nodes[i];
            if (!node.IsIntegerLike || node.Value == node.Min || !seen.Add((node.Kind, node.Value)))
            {
                continue;
            }

            int[] equal = [.. Enumerable.Range(i, state.Nodes.Count - i)
                .Where(j => state.Nodes[j].Kind == node.Kind && state.Nodes[j].Value == node.Value)];
            if (equal.Length > 1)
            {
                progress |= await ShrinkHelper.Lower(state, equal, 2);
                if (equal[^1] < state.Nodes.Count)
                {
                    progress |= await ShrinkHelper.Lower(state, equal, 1);
                }
            }
        }

        return progress;
    }
}