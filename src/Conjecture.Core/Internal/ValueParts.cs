// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Collections;
using System.Collections.Concurrent;
using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using System.Runtime.CompilerServices;

namespace Conjecture.Internal;

/// <summary>A part of a value.</summary>
/// <param name="Name">The name of the property or field. An item of a tuple is always <c>Item1</c> and so on here.</param>
/// <param name="Value">The value of the part.</param>
/// <param name="Names">The names in the part, if it is a tuple.</param>
internal readonly record struct ValuePart(string Name, object? Value, TupleNames? Names)
{
    /// <summary>The same part with the name that the code gives it, when <paramref name="names"/> has one.</summary>
    internal ValuePart Rename(TupleNames? names)
    {
        return names?.Find(Name) is { } item ? this with { Name = item.Name, Names = item.Names } : this;
    }
}

/// <summary>A part at any depth of a value, such as <c>Order.Buyer.Age</c>.</summary>
/// <param name="Path">The names of <paramref name="Steps"/>, with dots between them.</param>
/// <param name="Steps">The part of the value, the part of that part, and so on.</param>
internal sealed record NestedPart(string Path, IReadOnlyList<ValuePart> Steps)
{
    internal object? Value => Steps[^1].Value;

    /// <summary>The path with the names that the code gives the items of tuples, and the names in the part.</summary>
    /// <param name="names">The names in the whole value.</param>
    internal (string Path, TupleNames? Names) Rename(TupleNames? names)
    {
        List<string> path = [];
        foreach (var step in Steps)
        {
            var renamed = step.Rename(names);
            path.Add(renamed.Name);
            names = renamed.Names;
        }

        return (string.Join('.', path), names);
    }
}

/// <summary>
/// The parts of a value that has other values in it, such as a record or a tuple. It reads the fields behind the properties, so no
/// code of the type runs. A property that is calculated is no part.
/// </summary>
internal static class ValueParts
{
    // Objects can contain themselves.
    private const int MaxDepth = 5;
    private const int MaxNamedDepth = 3;

    private static readonly ConcurrentDictionary<Type, (string Name, FieldInfo Field, TupleNames? Names)[]> Known = new();

    /// <summary>The parts of <paramref name="value"/> with their names. There are none for a type of .NET, except for a tuple.</summary>
    internal static IReadOnlyList<ValuePart> Of(object? value)
    {
        return value switch
        {
            null or Enum or IEnumerable or Delegate => [],
            ITuple tuple => [.. Enumerable.Range(0, tuple.Length).Select(i => new ValuePart($"Item{i + 1}", tuple[i], null))],
            _ => [.. Known.GetOrAdd(value.GetType(), Find).Select(part => new ValuePart(part.Name, part.Field.GetValue(value), part.Names))],
        };
    }

    /// <summary>The parts of <paramref name="value"/> and the parts in them. Those that are not in another part come first.</summary>
    internal static IReadOnlyList<NestedPart> AllOf(object? value)
    {
        List<NestedPart> all = [];
        List<NestedPart> level = [.. Of(value).Select(static part => new NestedPart(part.Name, [part]))];
        for (var depth = 1; level.Count > 0; depth++)
        {
            all.AddRange(level);
            level = depth == MaxNamedDepth ? []
                : [.. level.SelectMany(static outer => Of(outer.Value).Select(part => new NestedPart($"{outer.Path}.{part.Name}", [.. outer.Steps, part])))];
        }

        return all;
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
        return parts.Count == 0 ? HaveSameText(first, second)
            : parts.Zip(Of(second)).All(pair => HaveSameContent(pair.First.Value, pair.Second.Value, depth + 1));
    }

    // The Equals of a value like a JsonElement or Memory<T> only looks at where its content is.
    private static bool HaveSameText(object first, object second)
    {
        return first is ValueType && ValueDisplay.IsFrameworkType(first.GetType())
            ? ValueDisplay.Format(first) == ValueDisplay.Format(second)
            : first is not (ValueType or string);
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
    private static (string Name, FieldInfo Field, TupleNames? Names)[] Find(Type type)
    {
        if (ValueDisplay.IsFrameworkType(type))
        {
            return [];
        }

        const BindingFlags hidden = BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.DeclaredOnly;
        var properties = type.GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Select(static p => (p.Name, Field: p.DeclaringType!.GetField($"<{p.Name}>k__BackingField", hidden) ?? p.DeclaringType.GetField($"<{p.Name}>i__Field", hidden), Names: TupleNames.Of(p, p.PropertyType)))
            .Where(static part => part.Field is not null)
            .Select(static part => (part.Name, part.Field!, part.Names));
        return [.. properties, .. type.GetFields(BindingFlags.Public | BindingFlags.Instance).Select(static f => (f.Name, f, TupleNames.Of(f, f.FieldType)))];
    }
}