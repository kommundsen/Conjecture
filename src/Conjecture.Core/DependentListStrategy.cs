// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using Conjecture.Internal;

namespace Conjecture;

/// <summary>Makes lists in which an item depends on the ones before it: it can refer to them, or has to differ from them.</summary>
internal sealed class DependentListStrategy<T>(Func<List<T>, Strategy<T>> create, Func<T, object?>? distinctBy, int minSize, int maxSize)
    : Strategy<List<T>>
{
    private const int MaxAttemptsPerElement = 200;

    internal override List<T> Generate(ConjectureData data)
    {
        var size = CollectionElements.DrawSize(data, minSize, maxSize);
        var sizeNode = data.NodeCount - 1;
        List<T> list = new(size);
        HashSet<object?> keys = [];
        var starts = data.StartCollection(size);
        while (list.Count < size)
        {
            if (!TryAdd(data, list, keys))
            {
                if (list.Count < minSize)
                {
                    data.MarkInvalid();
                    throw new UnsatisfiedAssumptionException("Couldn't find enough distinct items for the list.");
                }

                // The attempts are gone, so a replay must not look for this item.
                data.LowerInteger(sizeNode, (ulong)list.Count);
                break;
            }

            data.EndElement(starts, list.Count - 1);
        }

        data.EndCollection(starts, list.Count);
        return list;
    }

    private bool TryAdd(ConjectureData data, List<T> list, HashSet<object?> keys)
    {
        var strategy = create(list);
        var start = data.NodeCount;
        for (var attempt = 0; attempt < MaxAttemptsPerElement; attempt++)
        {
            var element = strategy.Generate(data);
            if (distinctBy is null || keys.Add(distinctBy(element)))
            {
                list.Add(element);
                return true;
            }

            data.TruncateNodes(start);
        }

        return false;
    }
}
