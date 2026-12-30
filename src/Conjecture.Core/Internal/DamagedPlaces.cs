// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

namespace Conjecture.Internal;

/// <summary>
/// Numbers the bytes of a file that gets several changes. The bytes of the valid file keep their numbers, and added ones come after them.
/// So when the shrinker leaves out a change, the ones after it still change the same bytes.
/// </summary>
internal sealed class DamagedPlaces(int length)
{
    private readonly List<FileEdit> edits = [];

    /// <summary>How many numbers there are. Some can be of bytes that are gone.</summary>
    internal int Count => length + edits.Sum(static edit => edit.Added);

    /// <summary>Notes a change that moves bytes.</summary>
    internal void Add(FileEdit edit)
    {
        edits.Add(edit);
    }

    /// <summary>Whether the byte with the number <paramref name="place"/> is gone.</summary>
    internal bool IsGone(int place)
    {
        _ = Find(place, out var isGone);
        return isGone;
    }

    /// <summary>
    /// Where the byte with the number <paramref name="place"/> is now. If it is gone, that is the one before it. Then no lower number
    /// leads to the same byte, which the shrinker would prefer.
    /// </summary>
    internal int Find(int place)
    {
        return Find(place, out _);
    }

    private int Find(int place, out bool isGone)
    {
        isGone = false;
        var at = place;
        var next = 0;
        if (place >= length)
        {
            var inAdded = place - length;
            while (inAdded >= edits[next].Added)
            {
                inAdded -= edits[next++].Added;
            }

            at = edits[next++].At + inAdded;
        }

        for (; next < edits.Count; next++)
        {
            var moved = edits[next].Move(at);
            isGone |= moved is null;
            at = moved ?? Math.Max(0, edits[next].At - 1);
        }

        return at;
    }
}
