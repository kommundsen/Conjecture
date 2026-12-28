// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

namespace Conjecture.Internal;

/// <summary>Draws the size and the elements of a collection.</summary>
internal static class CollectionElements
{
    /// <summary>
    /// How many more items than it must a collection gets at most, and a string how many more characters. With no limit but
    /// <see cref="int.MaxValue"/>, a test would never end.
    /// </summary>
    private const int LargestRange = 100_000;

    /// <summary>The largest size that is drawn, which is lower than a very high <paramref name="maxSize"/>.</summary>
    internal static int LimitSize(int minSize, int maxSize)
    {
        return maxSize - minSize > LargestRange ? minSize + LargestRange : maxSize;
    }

    internal static int DrawSize(ConjectureData data, int minSize, int maxSize)
    {
        var limited = LimitSize(minSize, maxSize);
        if (limited < maxSize)
        {
            data.NoteLimitedSize(limited);
        }

        maxSize = limited;
        var chosen = EdgeCases.Size(data.EdgeCaseRandom, (ulong)(maxSize - minSize));
        return (int)data.NextInteger((ulong)minSize, (ulong)maxSize, chosen + (ulong)minSize);
    }

    /// <summary>Draws <paramref name="size"/> elements. In one of four collections, many elements repeat an earlier one.</summary>
    internal static T[] Generate<T>(ConjectureData data, Strategy<T> strategy, int size)
    {
        var elements = new T[size];
        var random = data.EdgeCaseRandom;
        if (size < 2 || random is null || random.Below(4) != 0)
        {
            var starts = data.StartCollection(size);
            for (var i = 0; i < size; i++)
            {
                elements[i] = strategy.Generate(data);
                data.EndElement(starts, i);
            }

            data.EndCollection(starts, size);
            return elements;
        }

        var repeatable = new int[size + 1];
        repeatable[0] = data.NodeCount;
        for (var i = 0; i < size; i++)
        {
            if (i > 0 && random.Below(3) == 0)
            {
                var earlier = random.Below(i);
                data.RepeatNodes(repeatable[earlier], repeatable[earlier + 1]);
            }

            elements[i] = strategy.Generate(data);
            data.RepeatNodes(0, 0);
            repeatable[i + 1] = data.NodeCount;
        }

        return elements;
    }
}