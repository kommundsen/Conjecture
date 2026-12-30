// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

namespace Conjecture.Internal;

/// <summary>The same as <see cref="DamagedPlaces"/> for the values in a JSON file.</summary>
internal sealed class DamagedValues
{
    // Where the value with each number starts now, or null if it is gone.
    private readonly List<int?> starts = [];

    /// <summary>How many numbers there are. Some can be of values that are gone.</summary>
    internal int Count => starts.Count;

    /// <summary>Notes what is in the file after <paramref name="edit"/>.</summary>
    /// <param name="edit">The last change, or <see langword="null"/> if there was none yet.</param>
    /// <param name="values">The values in the file now.</param>
    internal void Update(FileEdit? edit, List<JsonDamage.Value> values)
    {
        HashSet<int> added = [.. values.Select(static value => value.Start)];
        for (var i = 0; i < starts.Count; i++)
        {
            var moved = starts[i] is { } start ? edit?.Move(start) : null;
            starts[i] = moved is { } at && added.Remove(at) ? at : null;
        }

        starts.AddRange(values.Where(value => added.Contains(value.Start)).Select(static value => (int?)value.Start));
    }

    /// <summary>Whether the value with the number <paramref name="place"/> is gone.</summary>
    internal bool IsGone(int place)
    {
        return starts[place] is null;
    }

    /// <summary>The index of the value with the number <paramref name="place"/>, or of the one before it if it is gone.</summary>
    internal int Find(int place, List<JsonDamage.Value> values)
    {
        // Nothing removes the first value, which is the whole file.
        while (starts[place] is null)
        {
            place--;
        }

        return values.FindIndex(value => value.Start == starts[place]);
    }
}
