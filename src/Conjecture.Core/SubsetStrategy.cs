// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using Conjecture.Internal;

namespace Conjecture;

internal sealed class SubsetStrategy<T>(T[] values, int minSize, int maxSize) : Strategy<T[]>
{
    internal override T[] Generate(ConjectureData data)
    {
        var random = data.EdgeCaseRandom;
        var wanted = random is null ? 0 : ChooseSize(random);
        var included = new bool[values.Length];
        var count = 0;

        // Each value has a number of its own, so that leaving one out doesn't change the others. The last value comes first,
        // because the shrinker prefers 0 in the first numbers. That leaves the first values.
        for (var i = values.Length - 1; i >= 0; i--)
        {
            // Of the i + 1 values that are left, as many are needed as the size still lacks.
            ulong? chosen = random is null ? null : random.Below(i + 1) < wanted - count ? 1UL : 0UL;
            if (data.NextInteger(0, 1, chosen) == 1 && count < maxSize)
            {
                included[i] = true;
                count++;
            }
        }

        for (var i = 0; count < minSize; i++)
        {
            if (!included[i])
            {
                included[i] = true;
                count++;
            }
        }

        var subset = new T[count];
        var next = 0;
        for (var i = 0; i < values.Length; i++)
        {
            if (included[i])
            {
                subset[next++] = values[i];
            }
        }

        return subset;
    }

    private int ChooseSize(IRandom random)
    {
        var range = maxSize - minSize;
        return minSize + (int)(EdgeCases.Size(random, (ulong)range) ?? (ulong)random.Below(range + 1));
    }
}
