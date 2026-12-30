// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

namespace Conjecture.Internal;

/// <summary>
/// Lowers a number that is the limit of a later one, and chooses that one again together with the number next to it. A graph with three
/// edges needs four nodes for a star but only three for a triangle, and no single change gets from one to the other.
/// </summary>
internal sealed class LowerLimitPass : IShrinkPass
{
    // Trying all pairs is only worth it for a few values.
    private const ulong MostValues = 8;

    public string PassName => "lower_limit";

    public async ValueTask<bool> TryReduce(ShrinkState state)
    {
        if (state.Nodes.Count > ShrinkHelper.Large)
        {
            return false;
        }

        var progress = false;
        for (var i = 0; i < state.Nodes.Count; i++)
        {
            while (i < state.Nodes.Count && await TryLower(state, i))
            {
                progress = true;
            }
        }

        return progress;
    }

    private async ValueTask<bool> TryLower(ShrinkState state, int index)
    {
        var nodes = state.Nodes;
        var number = nodes[index];
        if (number.Kind != IRNodeKind.Integer || number.Value <= number.Min)
        {
            return false;
        }

        // The run moves values into the new limits.
        var lowered = await state.FindUsedNodes(ShrinkHelper.Replace(nodes, index, number.WithValue(number.Value - 1)), PassName);
        if (lowered is null)
        {
            return !ReferenceEquals(state.Nodes, nodes);
        }

        if (lowered.Count != nodes.Count)
        {
            return false;
        }

        int[] moved = [.. Enumerable.Range(index + 1, nodes.Count - index - 1).Where(i => lowered[i].Value != nodes[i].Value)];
        if (moved is not [var changed] || !HasFewValues(lowered[changed]))
        {
            return false;
        }

        foreach (var neighbour in (int[])[changed - 1, changed + 1])
        {
            if (neighbour <= index || neighbour >= nodes.Count || !HasFewValues(lowered[neighbour]))
            {
                continue;
            }

            for (var value = lowered[changed].Min; value <= lowered[changed].Max; value++)
            {
                for (var other = lowered[neighbour].Min; other <= lowered[neighbour].Max; other++)
                {
                    IRNode[] candidate = [.. lowered];
                    candidate[changed] = candidate[changed].WithValue(value);
                    candidate[neighbour] = candidate[neighbour].WithValue(other);
                    if (await state.TryUpdate(candidate))
                    {
                        return true;
                    }
                }
            }
        }

        return false;
    }

    private static bool HasFewValues(IRNode node)
    {
        return node.Kind == IRNodeKind.Integer && node.Max - node.Min < MostValues;
    }
}