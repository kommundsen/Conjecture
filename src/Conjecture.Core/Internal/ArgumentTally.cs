// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Globalization;

namespace Conjecture.Internal;

/// <summary>Counts the kinds of values that one argument of a test got.</summary>
internal sealed class ArgumentTally(string name)
{
    private const int MostKinds = 8;

    private readonly Dictionary<string, (int Order, long Count)> kinds = [];
    private double smallest = double.PositiveInfinity;
    private double largest = double.NegativeInfinity;
    private string? unit;
    private (string Kind, IComparable First, IComparable Last)? moments;

    internal string Name => name;

    internal void Add(ValueKind kind)
    {
        kinds[kind.Name] = (kind.Order, kinds.GetValueOrDefault(kind.Name).Count + 1);
        if (kind.Number is { } number)
        {
            smallest = Math.Min(smallest, number);
            largest = Math.Max(largest, number);
            unit = kind.Unit;
        }

        if (kind.Moment is { } moment && (moments is null || moments.Value.Kind == kind.Name))
        {
            moments = (kind.Name,
                moments is { } known && known.First.CompareTo(moment) <= 0 ? known.First : moment,
                moments is { } other && other.Last.CompareTo(moment) >= 0 ? other.Last : moment);
        }
    }

    /// <summary>Lists the kinds with their shares, or returns <see langword="null"/> if there is nothing to say about the values.</summary>
    internal string? Describe()
    {
        if (kinds.Count == 1)
        {
            var only = kinds.Keys.First();
            var suffix = unit is null ? "" : $" {unit}";
            return only == ValueKind.Other.Name ? null
                : moments is not null ? NameOf(only)
                : smallest < largest ? string.Create(CultureInfo.InvariantCulture, $"{smallest} to {largest}{suffix}")
                : unit is not null ? string.Create(CultureInfo.InvariantCulture, $"{smallest}{suffix}")
                : $"{only} 100%";
        }

        var total = kinds.Values.Sum(static kind => kind.Count);
        var shown = kinds.OrderByDescending(static kind => kind.Value.Count).Take(MostKinds).ToList();
        var parts = shown
            .OrderBy(static kind => kind.Value.Order)
            .ThenBy(static kind => kind.Key, StringComparer.Ordinal)
            .Select(kind => $"{NameOf(kind.Key)} {ExampleTally.Percent(kind.Value.Count, total)}");
        if (kinds.Count > MostKinds)
        {
            var rest = total - shown.Sum(static kind => kind.Value.Count);
            parts = parts.Append($"others {ExampleTally.Percent(rest, total)}");
        }

        return string.Join(", ", parts);
    }

    private string NameOf(string kind)
    {
        return moments is not { } range || range.Kind != kind ? kind
            : range.First.CompareTo(range.Last) == 0 ? ValueDisplay.Format(range.First)
            : $"{ValueDisplay.Format(range.First)} to {ValueDisplay.Format(range.Last)}";
    }
}