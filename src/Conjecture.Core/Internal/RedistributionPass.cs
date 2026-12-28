// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

// Derived from the Python Hypothesis library.
// Original copyright: Copyright (c) 2013-present, David R. MacIver and contributors.

namespace Conjecture.Internal;

/// <summary>
/// Moves as much as possible from a number to the next one, or to the same one in the next element of a collection, for bugs that
/// depend on both.
/// </summary>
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
                progress |= await TryMove(state, i, i + 1, step);
            }

            progress |= await TryBorrow(state, i);
        }

        for (var i = 0; i < state.Collections.Count; i++)
        {
            for (var element = 0; i < state.Collections.Count && element < state.Collections[i].Count - 1; element++)
            {
                progress |= await TryMoveToNextElement(state, state.Collections[i], element);
            }
        }

        return progress;
    }

    /// <summary>Moves between numbers that aren't next to each other, such as the values of a dictionary, which have a key in between.</summary>
    private static async ValueTask<bool> TryMoveToNextElement(ShrinkState state, CollectionSpan collection, int element)
    {
        var from = NumbersIn(element);
        var to = NumbersIn(element + 1);
        if (from.Length != to.Length)
        {
            return false;
        }

        foreach (var (left, right) in from.Zip(to))
        {
            foreach (var step in Steps)
            {
                // After a move, the elements can be somewhere else. The passes run again anyway.
                if (right > left + 1 && await TryMove(state, left, right, step))
                {
                    return true;
                }
            }
        }

        return false;

        int[] NumbersIn(int index)
        {
            var start = collection.Starts[index];
            return [.. Enumerable.Range(start, collection.Starts[index + 1] - start).Where(i => state.Nodes[i].Kind == IRNodeKind.Integer)];
        }
    }

    /// <summary>
    /// Lowers a number by 1 and raises the next one to its maximum, or the one before that. A strategy for large numbers draws them in parts,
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

        // Numbers count 0, -1, 1, -2, 2, ... so the last one has the other sign than the first one of the next part.
        return await TrySet(right.Max) || (right.Max - right.Min > 1 && await TrySet(right.Max - 1));

        ValueTask<bool> TrySet(ulong value)
        {
            var candidate = ShrinkHelper.Replace(state.Nodes, index, left.WithValue(left.Value - 1));
            candidate[index + 1] = right.WithValue(value);
            return state.TryUpdate(candidate);
        }
    }

    private static async ValueTask<bool> TryMove(ShrinkState state, int leftIndex, int rightIndex, ulong step)
    {
        if (rightIndex >= state.Nodes.Count)
        {
            return false;
        }

        var left = state.Nodes[leftIndex];
        var right = state.Nodes[rightIndex];
        if (left.Kind != IRNodeKind.Integer || right.Kind != IRNodeKind.Integer)
        {
            return false;
        }

        var largest = Math.Min(left.Value - left.Min, right.Max - right.Value);
        return await ShrinkHelper.Lower(left.Value, left.Value - largest, step, value =>
        {
            // The left number can decide whether the right one is drawn at all.
            if (rightIndex >= state.Nodes.Count)
            {
                return ValueTask.FromResult(false);
            }

            var candidate = ShrinkHelper.Replace(state.Nodes, leftIndex, left.WithValue(value));
            candidate[rightIndex] = right.WithValue(right.Value + (left.Value - value));
            return state.TryUpdate(candidate);
        });
    }
}