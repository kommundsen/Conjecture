// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

namespace Conjecture.Internal;

/// <summary>
/// The same as <see cref="DamagedPlaces"/> for the values in a JSON file. It only notes the added values, because a file can have thousands.
/// </summary>
internal sealed class DamagedValues
{
    private readonly List<JsonDamage.Value> valid;
    private readonly List<(FileEdit Edit, List<int> AddedStarts)> edits = [];

    /// <param name="valid">What is in the valid file.</param>
    internal DamagedValues(List<JsonDamage.Value> valid)
    {
        this.valid = valid;
        Current = valid;
    }

    /// <summary>What is in the file now.</summary>
    internal List<JsonDamage.Value> Current { get; private set; }

    /// <summary>How many numbers there are. Some can be of values that are gone.</summary>
    internal int Count => valid.Count + edits.Sum(static change => change.AddedStarts.Count);

    /// <summary>Notes a change.</summary>
    /// <param name="edit">Where it was.</param>
    /// <param name="values">What is in the file after it.</param>
    internal void Add(FileEdit edit, List<JsonDamage.Value> values)
    {
        // A value that was set to another one keeps its number.
        var isSet = edit.Removed > 0 && IndexOf(edit.At) >= 0;
        var from = isSet ? edit.At + 1 : edit.At;
        var to = edit.At + edit.Added;
        edits.Add((edit, [.. values.Where(value => value.Start >= from && value.Start < to).Select(static value => value.Start)]));
        Current = values;
    }

    /// <summary>Whether the value with the number <paramref name="place"/> is gone.</summary>
    internal bool IsGone(int place)
    {
        return StartOf(place) is null;
    }

    /// <summary>The index of the value with the number <paramref name="place"/>, or of the one before it if it is gone.</summary>
    internal int Find(int place)
    {
        // Nothing removes the first value, which is the whole file.
        int? start;
        while ((start = StartOf(place)) is null)
        {
            place--;
        }

        return IndexOf(start.Value);
    }

    /// <summary>Where the value with the number <paramref name="place"/> starts now, or <see langword="null"/> if it is gone.</summary>
    private int? StartOf(int place)
    {
        int? start;
        var next = 0;
        if (place < valid.Count)
        {
            start = valid[place].Start;
        }
        else
        {
            var inAdded = place - valid.Count;
            while (inAdded >= edits[next].AddedStarts.Count)
            {
                inAdded -= edits[next++].AddedStarts.Count;
            }

            start = edits[next++].AddedStarts[inAdded];
        }

        for (; next < edits.Count && start is { } at; next++)
        {
            start = edits[next].Edit.Move(at);
        }

        return start;
    }

    /// <summary>The index of the value that starts at <paramref name="start"/> now, or a negative number. They are in the order of the file.</summary>
    private int IndexOf(int start)
    {
        var (low, high) = (0, Current.Count - 1);
        while (low <= high)
        {
            var middle = (low + high) / 2;
            if (Current[middle].Start == start)
            {
                return middle;
            }

            (low, high) = Current[middle].Start < start ? (middle + 1, high) : (low, middle - 1);
        }

        return -1;
    }
}