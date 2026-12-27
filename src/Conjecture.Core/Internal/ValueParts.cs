// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Collections;
using System.Collections.Concurrent;
using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using System.Runtime.CompilerServices;

namespace Conjecture.Internal;

/// <summary>
/// The parts of a value that has other values in it, such as a record or a tuple. It reads the fields behind the properties, so no
/// code of the type runs. A property that is calculated is no part.
/// </summary>
internal static class ValueParts
{
    // Objects can contain themselves.
    private const int MaxDepth = 5;

    private static readonly ConcurrentDictionary<Type, (string Name, FieldInfo Field)[]> Known = new();

    /// <summary>The parts of <paramref name="value"/> with their names. There are none for a type of .NET, except for a tuple.</summary>
    internal static IReadOnlyList<(string Name, object? Value)> Of(object? value)
    {
        return value switch
        {
            null or Enum or IEnumerable or Delegate => [],
            ITuple tuple => [.. Enumerable.Range(0, tuple.Length).Select(i => ($"Item{i + 1}", tuple[i]))],
            _ => [.. Known.GetOrAdd(value.GetType(), Find).Select(part => (part.Name, part.Field.GetValue(value)))],
        };
    }

    /// <summary>Whether two values have the same content, as far as that can be seen without running code of their types.</summary>
    internal static bool HaveSameContent(object? first, object? second, int depth = 0)
    {
        if (Experiment.IsSame(first, second) || depth > MaxDepth)
        {
            return true;
        }

        if (first is null || first.GetType() != second?.GetType())
        {
            return false;
        }

        if (first is ICollection items)
        {
            return items.Cast<object?>().SequenceEqual(((ICollection)second).Cast<object?>(), new ContentComparer(depth + 1));
        }

        // An object without visible parts can't be compared, and two of them are never the same object.
        var parts = Of(first);
        return parts.Count == 0 ? first is not (ValueType or string)
            : parts.Zip(Of(second)).All(pair => HaveSameContent(pair.First.Value, pair.Second.Value, depth + 1));
    }

    private sealed class ContentComparer(int depth) : IEqualityComparer<object?>
    {
        public new bool Equals(object? x, object? y)
        {
            return HaveSameContent(x, y, depth);
        }

        public int GetHashCode(object? obj)
        {
            return 0;
        }
    }

    [UnconditionalSuppressMessage("Trimming", "IL2070", Justification = "A trimmed member is only missing from the message.")]
    [UnconditionalSuppressMessage("Trimming", "IL2075", Justification = "A trimmed member is only missing from the message.")]
    private static (string Name, FieldInfo Field)[] Find(Type type)
    {
        if (ValueDisplay.IsFrameworkType(type))
        {
            return [];
        }

        const BindingFlags hidden = BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.DeclaredOnly;
        var properties = type.GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Select(static p => (p.Name, Field: p.DeclaringType!.GetField($"<{p.Name}>k__BackingField", hidden) ?? p.DeclaringType.GetField($"<{p.Name}>i__Field", hidden)))
            .Where(static part => part.Field is not null)
            .Select(static part => (part.Name, part.Field!));
        return [.. properties, .. type.GetFields(BindingFlags.Public | BindingFlags.Instance).Select(static f => (f.Name, f))];
    }
}