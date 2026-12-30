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

        // Collections that have to stay equal, or equal apart from the case, can only shrink together.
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
            var failures = 0;
            for (var end = state.Collections[index].Count; end >= count;)
            {
                var isLarge = state.Collections[index].Count > ShrinkHelper.Large;
                if (isLarge && failures == ShrinkHelper.MostFailuresInLarge)
                {
                    break;
                }

                var targets = together ? SameSize(state, index) : [state.Collections[index]];
                if (together && targets.Length < 2)
                {
                    return progress;
                }

                var candidate = Without(state.Nodes, targets, end - count, count);
                if (!await state.TryUpdate(together ? candidate : WithMovedLinks(candidate, targets[0], end - count, count))
                    && !await state.TryUpdate(candidate)
                    && !await state.TryUpdate(Without(state.Nodes, targets, end - count, count, lowersNumberBefore: false))
                    && (together || !await state.TryUpdate(Without(WithFirstValuesAlone(state.Nodes, targets[0]), targets, end - count, count))))
                {
                    end -= isLarge ? count : 1;
                    failures++;
                    continue;
                }

                progress = true;
                failures = 0;
                if (index >= state.Collections.Count)
                {
                    return progress;
                }

                end = Math.Min(end - count, state.Collections[index].Count);
            }
        }

        return progress;
    }

    /// <summary>
    /// The collection at <paramref name="index"/>, and all later ones of the same size. Leaves out the ones inside another
    /// one of these, because removing their elements moves the elements of the outer one.
    /// </summary>
    private static CollectionSpan[] SameSize(ShrinkState state, int index)
    {
        List<CollectionSpan> found = [state.Collections[index]];
        foreach (var other in state.Collections.Skip(index + 1))
        {
            if (other.Count == found[0].Count && other.SizeNode >= found[^1].End)
            {
                found.Add(other);
            }
        }

        return [.. found];
    }

    private static List<IRNode> Without(IReadOnlyList<IRNode> nodes, CollectionSpan[] collections, int start, int count, bool lowersNumberBefore = true)
    {
        List<IRNode> candidate = [.. nodes];
        foreach (var collection in collections.Reverse())
        {
            var from = collection.Starts[start];
            candidate.RemoveRange(from, collection.Starts[start + count] - from);

            // When a number that was drawn before decides the size, that is the one to lower. But another list can decide it too, and
            // then the number before is only the last element of a list.
            var size = candidate[collection.SizeNode];
            var isFixed = lowersNumberBefore && size.Min == size.Max && collection.SizeNode > 0 && candidate[collection.SizeNode - 1].Kind == IRNodeKind.Integer;
            var sizeNode = isFixed ? collection.SizeNode - 1 : collection.SizeNode;
            size = candidate[sizeNode];
            candidate[sizeNode] = size.WithValue(Math.Max(size.Min, size.Value - Math.Min(size.Value, (ulong)count)));
        }

        return candidate;
    }

    /// <summary>
    /// An element can depend on the others in a way that only its strategy knows. Then no single change gets rid of the others.
    /// </summary>
    private static IReadOnlyList<IRNode> WithFirstValuesAlone(IReadOnlyList<IRNode> nodes, CollectionSpan collection)
    {
        if (collection.FirstValuesAlone is not { } values)
        {
            return nodes;
        }

        IRNode[] candidate = [.. nodes];
        for (var i = 0; i < values.Length; i++)
        {
            candidate[collection.Starts[i]] = candidate[collection.Starts[i]].WithValue(values[i]);
        }

        return candidate;
    }

    /// <summary>
    /// Items can refer to one of the elements by its index. After <paramref name="count"/> elements are gone, a link to a later element
    /// needs a lower index to refer to the same one. A number is taken for a link when it has the limits of one.
    /// </summary>
    /// <param name="candidate">The nodes without the elements.</param>
    /// <param name="collection">Where the collection was, with all elements.</param>
    /// <param name="start">The first element that is gone.</param>
    /// <param name="count">How many elements are gone.</param>
    private static List<IRNode> WithMovedLinks(List<IRNode> candidate, CollectionSpan collection, int start, int count)
    {
        List<IRNode> moved = [.. candidate];
        var removedNodes = collection.Starts[start + count] - collection.Starts[start];

        // An element can refer to the ones before it, and what comes after the collection can refer to all of them.
        for (var element = start + count; element <= collection.Count; element++)
        {
            var end = element < collection.Count ? collection.Starts[element + 1] - removedNodes : moved.Count;
            for (var i = collection.Starts[element] - removedNodes; i < end; i++)
            {
                var node = moved[i];
                if (node.Kind == IRNodeKind.Integer && node.Min == 0 && node.Max == (ulong)element - 1 && node.Value >= (ulong)(start + count))
                {
                    moved[i] = node.WithValue(node.Value - (ulong)count);
                }
            }
        }

        return moved;
    }
}