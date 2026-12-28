// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using Conjecture.Internal;

namespace Conjecture;

internal sealed class PermutationStrategy<T>(T[] values) : Strategy<T[]>
{
    // One in this many is in the given order, and one is in the opposite order. Chance never makes them from many values.
    private const int KnownOrderRarity = 16;

    internal override T[] Generate(ConjectureData data)
    {
        T[] shuffled = [.. values];
        var last = shuffled.Length - 1;
        var order = last > 0 ? data.EdgeCaseRandom?.Below(KnownOrderRarity) : null;

        // Each number says which of the values that are left comes next, so 0 keeps their order. Swapping would be faster,
        // but a swap moves two values, and then a failing example has one more in a strange place.
        for (var i = 0; i < last; i++)
        {
            ulong? chosen = order switch
            {
                0 => 0,
                1 => (ulong)(last - i),
                _ => null,
            };
            var skipped = (int)data.NextInteger(0, (ulong)(last - i), chosen);
            var next = shuffled[i + skipped];
            Array.Copy(shuffled, i, shuffled, i + 1, skipped);
            shuffled[i] = next;
        }

        return shuffled;
    }
}
