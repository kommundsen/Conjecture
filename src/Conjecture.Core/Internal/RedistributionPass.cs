// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

// Derived from the Python Hypothesis library.
// Original copyright: Copyright (c) 2013-present, David R. MacIver and contributors.

namespace Conjecture.Internal;

/// <summary>Moves as much as possible from a number to the next one, for bugs that depend on both.</summary>
internal sealed class RedistributionPass : IShrinkPass
{
    // Numbers count 0, -1, 1, -2, 2, ... so steps of 2 keep the sign.
    private static readonly ulong[] Steps = [2, 1, 3];

    public string PassName => "redistribution";

    public async ValueTask<bool> TryReduce(ShrinkState state)
    {
        var progress = false;
        for (var i = 0; i < state.Nodes.Count - 1; i++)
        {
            foreach (var step in Steps)
            {
                progress |= await TryMove(state, i, step);
            }

            progress |= await TryBorrow(state, i);
        }

        return progress;
    }

    /// <summary>
    /// Lowers a number by 1 and raises the next one to its maximum. A strategy for large numbers draws them in parts,
    /// and this gets from 1 followed by 0 to something smaller.
    /// </summary>
    private static async ValueTask<bool> TryBorrow(ShrinkState state, int index)
    {
        if (index >= state.Nodes.Count - 1)
        {
            return false;
        }

        var left = state.Nodes[index];
        var right = state.Nodes[index + 1];
        if (left.Kind != IRNodeKind.Integer || right.Kind != IRNodeKind.Integer || left.Value == left.Min || right.Value == right.Max)
        {
            return false;
        }

        var candidate = ShrinkHelper.Replace(state.Nodes, index, left.WithValue(left.Value - 1));
        candidate[index + 1] = right.WithValue(right.Max);
        return await state.TryUpdate(candidate);
    }

    private static async ValueTask<bool> TryMove(ShrinkState state, int index, ulong step)
    {
        if (index >= state.Nodes.Count - 1)
        {
            return false;
        }

        var left = state.Nodes[index];
        var right = state.Nodes[index + 1];
        if (left.Kind != IRNodeKind.Integer || right.Kind != IRNodeKind.Integer)
        {
            return false;
        }

        var largest = Math.Min(left.Value - left.Min, right.Max - right.Value);
        return await ShrinkHelper.Lower(left.Value, left.Value - largest, step, value =>
        {
            // The left number can decide whether the right one is drawn at all.
            if (index >= state.Nodes.Count - 1)
            {
                return ValueTask.FromResult(false);
            }

            var candidate = ShrinkHelper.Replace(state.Nodes, index, left.WithValue(value));
            candidate[index + 1] = right.WithValue(right.Value + (left.Value - value));
            return state.TryUpdate(candidate);
        });
    }
}