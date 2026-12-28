// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

namespace Conjecture.Internal;

/// <summary>
/// Keeps inputs small enough for the stack of a thread. A method that calls itself for each item and has large variables would fill
/// even a very large stack, and that ends the process.
/// </summary>
/// <param name="findUsed">Returns how many bytes of the stack were ever used, or <see langword="null"/>. Gets the last answer.</param>
internal sealed class StackGauge(Func<long, long?> findUsed)
{
    /// <summary>
    /// How much of the stack an input can take. That leaves room for one that is four times as large, and for another kind that
    /// needs a little more for each item.
    /// </summary>
    internal const long Comfortable = LargeStack.Bytes64 / 16 * 3;

    /// <summary>Less than this says nothing about the next size, because the runtime needs some too.</summary>
    private const long Noticeable = 1024 * 1024;

    private long used;
    private long atStart;
    private double bytesPerItem;

    /// <summary>The most items that are safe, from what all inputs so far needed.</summary>
    internal int MostItems { get; private set; } = int.MaxValue;

    /// <summary>Notes what doesn't depend on the number of items, after a run with only a few.</summary>
    internal void Start()
    {
        atStart = used = findUsed(used) ?? 0;
    }

    /// <summary>Looks at the stack after a run. Returns whether this input needs more for each item than all others so far.</summary>
    /// <param name="size">The number of items.</param>
    internal bool Note(int size)
    {
        if (findUsed(used) is not { } now || now <= used)
        {
            return false;
        }

        used = now;
        var perItem = (now - atStart) / (double)size;
        if (now - atStart < Noticeable || perItem <= bytesPerItem)
        {
            return false;
        }

        bytesPerItem = perItem;
        MostItems = (int)Math.Clamp(Comfortable / perItem, 1, int.MaxValue);
        return true;
    }
}