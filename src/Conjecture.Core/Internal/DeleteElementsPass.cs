// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

namespace Conjecture.Internal;

/// <summary>
/// Removes elements from lists, strings and other collections, and lowers the size to match. It starts with all elements
/// at once and halves the number until it is down to single ones.
/// </summary>
internal sealed class DeleteElementsPass : IShrinkPass
{
    public string PassName => "delete_elements";

    public async ValueTask<bool> TryReduce(ShrinkState state)
    {
        var progress = false;
        for (var i = 0; i < state.Collections.Count; i++)
        {
            progress |= await TryDelete(state, i, together: false);
        }

        // Elements that have to stay equal can only shrink together.
        for (var i = 0; i < state.Collections.Count; i++)
        {
            progress |= await TryDelete(state, i, together: true);
        }

        return progress;
    }

    private static async ValueTask<bool> TryDelete(ShrinkState state, int index, bool together)
    {
        var progress = false;
        for (var count = state.Collections[index].Count; count > 0; count /= 2)
        {
            // From the end, because the first elements are the ones that decide what the others mean.
            for (var end = state.Collections[index].Count; end >= count;)
            {
                var targets = together ? Equal(state, index) : [state.Collections[index]];
                if (together && targets.Length < 2)
                {
                    return progress;
                }

                if (!await state.TryUpdate(Without(state.Nodes, targets, end - count, count)))
                {
                    end--;
                    continue;
                }

                progress = true;
                if (index >= state.Collections.Count)
                {
                    return progress;
                }

                end = Math.Min(end - count, state.Collections[index].Count);
            }
        }

        return progress;
    }

    /// <summary>The collection at <paramref name="index"/>, and all later ones with the same nodes.</summary>
    private static CollectionSpan[] Equal(ShrinkState state, int index)
    {
        var first = state.Collections[index];
        return [.. state.Collections.Skip(index).Where(other => HasSameNodes(state.Nodes, first, other))];
    }

    private static bool HasSameNodes(IReadOnlyList<IRNode> nodes, CollectionSpan first, CollectionSpan second)
    {
        var length = first.End - first.SizeNode;
        if (first.Count != second.Count || length != second.End - second.SizeNode)
        {
            return false;
        }

        for (var i = 0; i < length; i++)
        {
            var a = nodes[first.SizeNode + i];
            var b = nodes[second.SizeNode + i];
            if (a.Kind != b.Kind || a.Value != b.Value)
            {
                return false;
            }
        }

        return true;
    }

    private static List<IRNode> Without(IReadOnlyList<IRNode> nodes, CollectionSpan[] collections, int start, int count)
    {
        List<IRNode> candidate = [.. nodes];
        foreach (var collection in collections.Reverse())
        {
            var from = collection.Starts[start];
            candidate.RemoveRange(from, collection.Starts[start + count] - from);

            // When a number that was drawn before decides the size, that is the one to lower.
            var size = candidate[collection.SizeNode];
            var isFixed = size.Min == size.Max && collection.SizeNode > 0 && candidate[collection.SizeNode - 1].Kind == IRNodeKind.Integer;
            var sizeNode = isFixed ? collection.SizeNode - 1 : collection.SizeNode;
            size = candidate[sizeNode];
            candidate[sizeNode] = size.WithValue(Math.Max(size.Min, size.Value - Math.Min(size.Value, (ulong)count)));
        }

        return candidate;
    }
}