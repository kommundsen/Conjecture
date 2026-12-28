// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Collections.Concurrent;
using System.Collections.Frozen;
using System.Collections.Immutable;
using System.Collections.ObjectModel;
using System.Diagnostics.CodeAnalysis;

namespace Conjecture.Internal;

/// <summary>
/// The collection types of .NET that are made from a list, a set or a dictionary. <c>BuiltInTypes</c> in <c>Conjecture.Generators</c>
/// has the same list.
/// </summary>
internal static class CollectionTypes
{
    internal static readonly HashSet<Type> Lists =
    [
        typeof(List<>), typeof(IList<>), typeof(ICollection<>), typeof(IEnumerable<>),
        typeof(IReadOnlyList<>), typeof(IReadOnlyCollection<>),
        typeof(Queue<>), typeof(Stack<>), typeof(LinkedList<>),
        typeof(Collection<>), typeof(ObservableCollection<>), typeof(ReadOnlyCollection<>),
        typeof(ConcurrentQueue<>), typeof(ConcurrentStack<>), typeof(ConcurrentBag<>),
        typeof(ImmutableArray<>), typeof(ImmutableList<>), typeof(IImmutableList<>), typeof(ImmutableQueue<>), typeof(ImmutableStack<>),
        typeof(Memory<>), typeof(ReadOnlyMemory<>),
    ];

    internal static readonly HashSet<Type> Sets =
    [
        typeof(HashSet<>), typeof(ISet<>), typeof(IReadOnlySet<>), typeof(ReadOnlySet<>),
        typeof(ImmutableHashSet<>), typeof(IImmutableSet<>), typeof(FrozenSet<>),
    ];

    internal static readonly HashSet<Type> SortedSets = [typeof(SortedSet<>), typeof(ImmutableSortedSet<>)];

    internal static readonly HashSet<Type> Dictionaries =
    [
        typeof(Dictionary<,>), typeof(IDictionary<,>), typeof(IReadOnlyDictionary<,>), typeof(ReadOnlyDictionary<,>),
        typeof(OrderedDictionary<,>), typeof(ConcurrentDictionary<,>),
        typeof(ImmutableDictionary<,>), typeof(IImmutableDictionary<,>), typeof(FrozenDictionary<,>),
    ];

    internal static readonly HashSet<Type> SortedDictionaries =
        [typeof(SortedDictionary<,>), typeof(SortedList<,>), typeof(ImmutableSortedDictionary<,>)];

    /// <summary>Makes a <paramref name="type"/> with the items of a list, or returns <see langword="null"/> if it isn't made from a list.</summary>
    internal static object? FromList<T>(Type type, List<T> items)
    {
        return type.IsAssignableFrom(typeof(List<T>)) ? items
            : type == typeof(Queue<T>) ? new Queue<T>(items)
            : type == typeof(Stack<T>) ? new Stack<T>(items)
            : type == typeof(LinkedList<T>) ? new LinkedList<T>(items)
            : type == typeof(Collection<T>) ? new Collection<T>(items)
            : type == typeof(ObservableCollection<T>) ? new ObservableCollection<T>(items)
            : type == typeof(ReadOnlyCollection<T>) ? new ReadOnlyCollection<T>(items)
            : type == typeof(ConcurrentQueue<T>) ? new ConcurrentQueue<T>(items)
            : type == typeof(ConcurrentStack<T>) ? new ConcurrentStack<T>(items)
            : type == typeof(ConcurrentBag<T>) ? new ConcurrentBag<T>(items)
            : type == typeof(ImmutableArray<T>) ? ImmutableArray.CreateRange(items)
            : type == typeof(ImmutableList<T>) || type == typeof(IImmutableList<T>) ? ImmutableList.CreateRange(items)
            : type == typeof(ImmutableQueue<T>) ? ImmutableQueue.CreateRange(items)
            : type == typeof(ImmutableStack<T>) ? ImmutableStack.CreateRange(items)
            : type == typeof(Memory<T>) ? (object)new Memory<T>([.. items])
            : type == typeof(ReadOnlyMemory<T>) ? (object)new ReadOnlyMemory<T>([.. items])
            : null;
    }

    /// <summary>Makes a <paramref name="type"/> with the items of a set, or returns <see langword="null"/> if it isn't made from a set.</summary>
    internal static object? FromSet<T>(Type type, ISet<T> items)
    {
        return type.IsInstanceOfType(items) ? items
            : type == typeof(ReadOnlySet<T>) ? new ReadOnlySet<T>(items)
            : type == typeof(ImmutableHashSet<T>) || type == typeof(IImmutableSet<T>) ? ImmutableHashSet.CreateRange(items)
            : type == typeof(ImmutableSortedSet<T>) ? ImmutableSortedSet.CreateRange(items)
            : type == typeof(FrozenSet<T>) ? items.ToFrozenSet()
            : null;
    }

    /// <summary>Makes a <paramref name="type"/> with the entries of a dictionary, or returns <see langword="null"/> if it isn't made from a dictionary.</summary>
    internal static object? FromDictionary<TKey, TValue>(Type type, IDictionary<TKey, TValue> entries)
        where TKey : notnull
    {
        return type.IsInstanceOfType(entries) ? entries
            : type == typeof(ReadOnlyDictionary<TKey, TValue>) ? new ReadOnlyDictionary<TKey, TValue>(entries)
            : type == typeof(OrderedDictionary<TKey, TValue>) ? new OrderedDictionary<TKey, TValue>(entries)
            : type == typeof(ConcurrentDictionary<TKey, TValue>) ? new ConcurrentDictionary<TKey, TValue>(entries)
            : type == typeof(SortedList<TKey, TValue>) ? new SortedList<TKey, TValue>(entries)
            : type == typeof(ImmutableDictionary<TKey, TValue>) || type == typeof(IImmutableDictionary<TKey, TValue>) ? ImmutableDictionary.CreateRange(entries)
            : type == typeof(ImmutableSortedDictionary<TKey, TValue>) ? ImmutableSortedDictionary.CreateRange(entries)
            : type == typeof(FrozenDictionary<TKey, TValue>) ? entries.ToFrozenDictionary()
            : null;
    }

    /// <summary>Whether <paramref name="type"/> is a <see cref="Memory{T}"/> or <see cref="ReadOnlyMemory{T}"/>.</summary>
    internal static bool IsMemory(Type type)
    {
        return type.IsConstructedGenericType && type.GetGenericTypeDefinition() is var definition
            && (definition == typeof(Memory<>) || definition == typeof(ReadOnlyMemory<>));
    }

    /// <summary>Whether <paramref name="type"/> is a <see cref="KeyValuePair{TKey, TValue}"/>.</summary>
    internal static bool IsPair(Type type)
    {
        return type.IsConstructedGenericType && type.GetGenericTypeDefinition() == typeof(KeyValuePair<,>);
    }

    /// <summary>The items of a <see cref="Memory{T}"/>, or <see langword="null"/> if <paramref name="value"/> is something else.</summary>
    [UnconditionalSuppressMessage("Trimming", "IL2075", Justification = "Without the method, a value is only shown in another way.")]
    internal static Array? ArrayOf(object value)
    {
        return IsMemory(value.GetType()) ? (Array?)value.GetType().GetMethod(nameof(Memory<>.ToArray))?.Invoke(value, null) : null;
    }

    /// <summary>The parts of a <see cref="KeyValuePair{TKey, TValue}"/>, or <see langword="null"/> if <paramref name="value"/> is something else.</summary>
    [UnconditionalSuppressMessage("Trimming", "IL2075", Justification = "Without the properties, a value is only shown in another way.")]
    internal static (object? Key, object? Value)? PartsOf(object value)
    {
        return IsPair(value.GetType())
            && value.GetType().GetProperty(nameof(KeyValuePair<,>.Key)) is { } key
            && value.GetType().GetProperty(nameof(KeyValuePair<,>.Value)) is { } item
            ? (key.GetValue(value), item.GetValue(value))
            : null;
    }
}