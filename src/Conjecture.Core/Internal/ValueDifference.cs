// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Collections;
using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Conjecture.Internal;

/// <summary>The first place where two values differ, such as <c>[2].Name</c>. The path is empty when it is the whole value.</summary>
internal sealed record ValueDifference(string Path, object? Expected, object? Actual)
{
    // A sequence without a known length may never end.
    private const int MaxSequenceLength = 10_000;

    /// <summary>
    /// Compares what is inside of two values. An <see cref="object.Equals(object)"/> that someone wrote decides for its type.
    /// Otherwise, collections are equal when their elements are, and other values when their parts are. Records and structs compare
    /// all of their fields, as they do themselves, and classes compare their public properties and fields.
    /// </summary>
    internal static ValueDifference? Find(object? expected, object? actual)
    {
        return Find(expected, actual, "", []);
    }

    /// <summary>Reads a sequence that does its work only when someone reads it, so that this happens once, and an exception shows up here.</summary>
    internal static object? ReadLazy(object? value)
    {
        return value is IEnumerable items and not string && ValueDisplay.IsFrameworkOrGenerated(value.GetType()) && !HasKnownLength(value)
            && !IsGrouping(value.GetType(), out _)
            ? items.Cast<object?>().Take(MaxSequenceLength).ToList()
            : value;
    }

    private static ValueDifference? Find(object? expected, object? actual, string path, HashSet<(Identity, Identity)> comparing)
    {
        if (ReferenceEquals(expected, actual) || (expected is not null && expected.Equals(actual)))
        {
            return null;
        }

        ValueDifference whole = new(path, expected, actual);
        if (expected is null || actual is null)
        {
            return whole;
        }

        if (!RuntimeHelpers.TryEnsureSufficientExecutionStack())
        {
            throw new ConjectureException("The results are nested too deeply to compare. Pass a comparer, or return the parts that matter.");
        }

        // A child can refer to its parent.
        var isValueType = expected.GetType().IsValueType;
        if (!isValueType && !comparing.Add((new(expected), new(actual))))
        {
            return null;
        }

        try
        {
            return FindInside(whole, expected, actual, comparing);
        }
        finally
        {
            if (!isValueType)
            {
                comparing.Remove((new(expected), new(actual)));
            }
        }
    }

    private static ValueDifference? FindInside(ValueDifference whole, object expected, object actual, HashSet<(Identity, Identity)> comparing)
    {
        if (EqualContents(expected, actual) is { } areEqual)
        {
            return areEqual ? null : whole;
        }

        var type = expected.GetType();
        var isFramework = ValueDisplay.IsFrameworkOrGenerated(type);
        if (expected is ITuple left && actual is ITuple right)
        {
            return left.Length != right.Length
                ? whole
                : FindFirst(Enumerable.Range(0, left.Length), i => Find(left[i], right[i], $"{whole.Path}.Item{i + 1}", comparing));
        }

        // The equality of a collection in .NET is about the object and not about its elements.
        var equality = EqualityOf(type);
        if (expected is IEnumerable and not string && actual is IEnumerable and not string && (isFramework || equality != Equality.Written))
        {
            var difference = FindInItems(whole, (IEnumerable)expected, (IEnumerable)actual, comparing);

            // A page of results can have a total next to its items.
            return difference is not null || isFramework ? difference
                : type != actual.GetType() ? whole
                : FindFirst(PartsOf(type, equality), part => FindInPart(part, whole, comparing));
        }

        if (type != actual.GetType() || equality == Equality.Written)
        {
            return whole;
        }

        // The public properties of a type in .NET, such as a stream, don't tell all about it.
        var isOpen = !ValueDisplay.IsFrameworkType(type) || (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(KeyValuePair<,>));
        var parts = isOpen ? PartsOf(type, equality) : [];
        return parts.Count == 0 ? whole : FindFirst(parts, part => FindInPart(part, whole, comparing));
    }

    /// <summary>Compares types of .NET that have a comparison of their own under another name. Returns <see langword="null"/> for others.</summary>
    private static bool? EqualContents(object expected, object actual)
    {
        return (expected, actual) switch
        {
            (StringBuilder left, StringBuilder right) => left.Equals(right),
            (JsonNode left, JsonNode right) => JsonNode.DeepEquals(left, right),
            (JsonElement left, JsonElement right) => JsonElement.DeepEquals(left, right),
            (JsonDocument left, JsonDocument right) => JsonElement.DeepEquals(left.RootElement, right.RootElement),
            _ => null,
        };
    }

    private static ValueDifference? FindInItems(ValueDifference whole, IEnumerable expected, IEnumerable actual, HashSet<(Identity, Identity)> comparing)
    {
        if (expected is Array left && actual is Array right
            && (left.Rank != right.Rank || Enumerable.Range(0, left.Rank).Any(i => left.GetLength(i) != right.GetLength(i))))
        {
            return whole;
        }

        if (IsGrouping(expected.GetType(), out var expectedKey) && IsGrouping(actual.GetType(), out var actualKey)
            && Find(expectedKey.GetValue(expected), actualKey.GetValue(actual), $"{whole.Path}.Key", comparing) is { } keyDifference)
        {
            return keyDifference;
        }

        var expectedItems = Read(expected);
        var actualItems = Read(actual);
        if (expectedItems.Count != actualItems.Count)
        {
            return whole;
        }

        if (HasOrder(expected) && HasOrder(actual))
        {
            return FindFirst(Enumerable.Range(0, expectedItems.Count), i => Find(expectedItems[i], actualItems[i], $"{whole.Path}[{i}]", comparing));
        }

        return HaveSameItems(expectedItems, actualItems, comparing) ? null : whole;
    }

    /// <summary>Whether each item has an equal one on the other side, in any order.</summary>
    private static bool HaveSameItems(List<object?> expected, List<object?> actual, HashSet<(Identity, Identity)> comparing)
    {
        // Most items have an equal key, which is fast to find. In a tuple, because a key can be null.
        Dictionary<ValueTuple<object?>, List<object?>> actualByKey = [];
        foreach (var item in actual)
        {
            ValueTuple<object?> key = new(KeyOf(item));
            if (!actualByKey.TryGetValue(key, out var items))
            {
                actualByKey[key] = items = [];
            }

            items.Add(item);
        }

        var left = expected.Where(item => !actualByKey.TryGetValue(new(KeyOf(item)), out var items) || !TryRemove(items, item)).ToList();

        // Two arrays, for example, are never equal, although their items can be.
        var candidates = actualByKey.Values.SelectMany(static items => items).ToList();
        return left.TrueForAll(item => TryRemove(candidates, item));

        bool TryRemove(List<object?> items, object? item)
        {
            var index = items.FindIndex(candidate => Find(item, candidate, "", comparing) is null);
            if (index >= 0)
            {
                items.RemoveAt(index);
            }

            return index >= 0;
        }
    }

    /// <summary>The key if <paramref name="item"/> is an entry of a dictionary, or else the item.</summary>
    private static object? KeyOf(object? item)
    {
        return item is DictionaryEntry entry ? entry.Key
            : item is not null && CollectionTypes.PartsOf(item) is (var key, _) ? key
            : item;
    }

    private static List<object?> Read(IEnumerable items)
    {
        var all = items.Cast<object?>();
        return [.. HasKnownLength(items) ? all : all.Take(MaxSequenceLength)];
    }

    private static ValueDifference? FindInPart(MemberInfo part, ValueDifference whole, HashSet<(Identity, Identity)> comparing)
    {
        var expected = Read(part, whole.Expected!, out var expectedFailure);
        var actual = Read(part, whole.Actual!, out var actualFailure);
        var path = $"{whole.Path}.{(part is FieldInfo field ? ValueDisplay.NameInSource(field) : part.Name)}";
        return expectedFailure?.GetType() != actualFailure?.GetType()
            ? new(path, expectedFailure ?? expected, actualFailure ?? actual)
            : Find(expected, actual, path, comparing);
    }

    private static object? Read(MemberInfo part, object value, out Exception? failure)
    {
        failure = null;
        try
        {
            return part is PropertyInfo property ? property.GetValue(value) : ((FieldInfo)part).GetValue(value);
        }
        catch (TargetInvocationException ex) when (ex.InnerException is not null)
        {
            failure = ex.InnerException;
            return null;
        }
    }

    private static ValueDifference? FindFirst<TPart>(IEnumerable<TPart> parts, Func<TPart, ValueDifference?> find)
    {
        return parts.Select(find).FirstOrDefault(static difference => difference is not null);
    }

    [UnconditionalSuppressMessage("Trimming", "IL2075", Justification = "Without the interface, only the first elements are compared.")]
    private static bool HasKnownLength(object value)
    {
        return value is ICollection || value.GetType().GetInterfaces().Any(static i => i.IsGenericType
            && (i.GetGenericTypeDefinition() == typeof(ICollection<>) || i.GetGenericTypeDefinition() == typeof(IReadOnlyCollection<>)));
    }

    private static bool HasOrder(object value)
    {
        return value is not IDictionary && !ValueDisplay.IsSet(value.GetType()) && !IsReadOnlyDictionary(value.GetType());
    }

    [UnconditionalSuppressMessage("Trimming", "IL2070", Justification = "Without the interface, the order of the entries counts.")]
    private static bool IsReadOnlyDictionary(Type type)
    {
        return type.GetInterfaces().Any(static i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IReadOnlyDictionary<,>));
    }

    [UnconditionalSuppressMessage("Trimming", "IL2070", Justification = "The code that made the group uses its key.")]
    [UnconditionalSuppressMessage("Trimming", "IL2075", Justification = "The code that made the group uses its key.")]
    private static bool IsGrouping(Type type, [NotNullWhen(true)] out PropertyInfo? key)
    {
        key = type.GetInterfaces().FirstOrDefault(static i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IGrouping<,>))
            ?.GetProperty(nameof(IGrouping<,>.Key));
        return key is not null;
    }

    [UnconditionalSuppressMessage("Trimming", "IL2070", Justification = "Equals is never trimmed from a type that is used.")]
    private static Equality EqualityOf(Type type)
    {
        var method = type.GetMethod(nameof(Equals), BindingFlags.Public | BindingFlags.Instance, [typeof(object)])!;
        return method.DeclaringType == typeof(object) ? Equality.Reference
            : method.DeclaringType != typeof(ValueType) && !method.IsDefined(typeof(CompilerGeneratedAttribute)) && !ValueDisplay.IsAnonymous(type) ? Equality.Written
            : IsRecordWithWrittenEquals(type) ? Equality.Written
            : Equality.Fields;
    }

    /// <summary>In a record, the compiler writes <c>Equals(object)</c>, which calls the <c>Equals</c> that the user can write.</summary>
    [UnconditionalSuppressMessage("Trimming", "IL2070", Justification = "Equals is never trimmed from a type that is used.")]
    private static bool IsRecordWithWrittenEquals(Type type)
    {
        return !ValueDisplay.IsAnonymous(type)
            && type.GetMethod(nameof(Equals), BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly, [type]) is { } own
            && own.GetParameters()[0].ParameterType == type
            && !own.IsDefined(typeof(CompilerGeneratedAttribute));
    }

    [UnconditionalSuppressMessage("Trimming", "IL2070", Justification = "Code that uses a part of the result keeps it.")]
    [UnconditionalSuppressMessage("Trimming", "IL2075", Justification = "Code that uses a part of the result keeps it.")]
    private static List<MemberInfo> PartsOf(Type type, Equality equality)
    {
        List<MemberInfo> parts = [];
        if (equality == Equality.Reference)
        {
            parts.AddRange(type.GetProperties(BindingFlags.Public | BindingFlags.Instance)
                .Where(static p => p.GetMethod is { IsPublic: true } && p.GetIndexParameters().Length == 0 && !p.PropertyType.IsByRefLike && !p.PropertyType.IsPointer));
            parts.AddRange(type.GetFields(BindingFlags.Public | BindingFlags.Instance));
            return parts;
        }

        for (var current = type; current is not null && current != typeof(object) && current != typeof(ValueType); current = current.BaseType)
        {
            parts.AddRange(current.GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.DeclaredOnly));
        }

        return parts;
    }

    private enum Equality
    {
        /// <summary>Two objects are never equal.</summary>
        Reference,

        /// <summary>The compiler or .NET compares all fields.</summary>
        Fields,

        /// <summary>Someone wrote what makes two values equal.</summary>
        Written,
    }

    /// <summary>Compares by reference, also when the type has an equality of its own.</summary>
    private readonly record struct Identity(object Value)
    {
        public bool Equals(Identity other)
        {
            return ReferenceEquals(Value, other.Value);
        }

        public override int GetHashCode()
        {
            return RuntimeHelpers.GetHashCode(Value);
        }
    }
}