// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

namespace Conjecture.Internal;

/// <summary>
/// Lowers two numbers with the same limits by the same amount, for bugs that need them close to each other, such as the
/// starts of two overlapping periods.
/// </summary>
internal sealed class CloseValuesPass : IShrinkPass
{
    // With many numbers, most pairs have nothing to do with each other.
    private const int MaxPartners = 4;

    // Numbers count 0, -1, 1, -2, 2, ... when they have two sides, so steps of 2 keep the sign and the distance.
    private static readonly ulong[] Steps = [2, 1];

    public string PassName => "close_values";

    public async ValueTask<bool> TryReduce(ShrinkState state)
    {
        var progress = false;
        StuckNodes stuck = new();
        for (var i = 0; i < state.Nodes.Count; i++)
        {
            var node = state.Nodes[i];
            var isLowered = false;
            var partners = 0;
            for (var j = i + 1; j < state.Nodes.Count && partners < MaxPartners && !stuck.IsStuck(state, node); j++)
            {
                if (!HasSameLimits(state.Nodes[i], state.Nodes[j]))
                {
                    continue;
                }

                partners++;
                foreach (var step in Steps)
                {
                    isLowered |= await TryLower(state, i, j, step);
                }

                if (i >= state.Nodes.Count)
                {
                    return progress || isLowered;
                }
            }

            stuck.Note(node, isLowered);
            progress |= isLowered;
        }

        return progress;
    }

    private static bool HasSameLimits(IRNode node, IRNode other)
    {
        // The last character of a string has fewer to choose from than the others.
        return node.Kind == other.Kind && node.Min == other.Min
            && (node.Kind == IRNodeKind.StringChar || (node.Kind == IRNodeKind.Integer && node.Max == other.Max));
    }

    private static async ValueTask<bool> TryLower(ShrinkState state, int first, int second, ulong step)
    {
        // A smaller example can have other nodes here.
        if (second >= state.Nodes.Count || !HasSameLimits(state.Nodes[first], state.Nodes[second]))
        {
            return false;
        }

        var a = state.Nodes[first];
        var b = state.Nodes[second];
        var smallest = Math.Min(a.Value, b.Value);

        // Another pass lowers equal numbers together.
        return a.Value != b.Value && await ShrinkHelper.Lower(smallest, a.Min, step, value =>
        {
            if (second >= state.Nodes.Count)
            {
                return ValueTask.FromResult(false);
            }

            var candidate = ShrinkHelper.Replace(state.Nodes, first, a.WithValue(a.Value - (smallest - value)));
            candidate[second] = b.WithValue(b.Value - (smallest - value));
            return state.TryUpdate(candidate);
        });
    }
}
