// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Collections.Concurrent;
using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using System.Reflection;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

using Conjecture.Generated;

namespace Conjecture.Internal;

/// <summary>
/// Finds the strategy for a type: a registered provider, a built-in type, or a type made of supported types, such as a
/// collection, tuple or union. <c>BuiltInTypes</c> in <c>Conjecture.Generators</c> says at compile time what is supported here.
/// </summary>
[RequiresUnreferencedCode("Finds providers and constructs strategies via reflection; not trim-safe.")]
[RequiresDynamicCode("Uses MakeGenericMethod for typed strategy dispatch; not NativeAOT-safe.")]
internal static class TypeStrategies
{
    private const BindingFlags Helpers = BindingFlags.NonPublic | BindingFlags.Static;

    // The same as in Strategy.Lists.
    private const int DefaultMaxSize = 100;

    /// <summary>A <see cref="BigInteger"/> has no limits. These are far outside of every other number type.</summary>
    private static readonly BigInteger LargestBigInteger = BigInteger.Pow(2, 255) - 1;

    private static readonly ConcurrentDictionary<Type, IGeneratableStrategy> Cache = new();

    private static readonly Dictionary<Type, Func<IGeneratableStrategy>> Simple = new()
    {
        [typeof(bool)] = Strategy.Booleans,
        [typeof(char)] = Strategy.Chars,
        [typeof(string)] = static () => Strategy.Strings(),
        [typeof(float)] = Strategy.Floats,
        [typeof(double)] = Strategy.Doubles,
        [typeof(Half)] = Strategy.Halves,
        [typeof(decimal)] = Strategy.Decimals,
        [typeof(Guid)] = Strategy.Guids,
        [typeof(DateTime)] = Strategy.DateTimes,
        [typeof(DateTimeOffset)] = Strategy.DateTimeOffsets,
        [typeof(DateOnly)] = Strategy.DateOnlys,
        [typeof(TimeOnly)] = Strategy.TimeOnlys,
        [typeof(TimeSpan)] = Strategy.TimeSpans,
        [typeof(Rune)] = Strategy.Runes,
        [typeof(Index)] = static () => Strategy.Indices(),
        [typeof(Range)] = static () => Strategy.Ranges(),
        [typeof(BigInteger)] = static () => Strategy.Integers(-LargestBigInteger, LargestBigInteger),
        [typeof(TimeZoneInfo)] = static () => Strategy.TimeZones(),
        [typeof(JsonElement)] = JsonStrategies.Elements,
        [typeof(JsonDocument)] = JsonStrategies.Documents,
        [typeof(JsonNode)] = JsonStrategies.Nodes,
        [typeof(JsonValue)] = JsonStrategies.ScalarNodes,
        [typeof(JsonArray)] = JsonStrategies.ArrayNodes,
        [typeof(JsonObject)] = JsonStrategies.ObjectNodes,
    };

    [ThreadStatic]
    private static HashSet<Type>? inProgress;

    internal static Strategy<T> For<T>()
    {
        return (Strategy<T>)For(typeof(T));
    }

    /// <summary>Finds the strategy for <paramref name="type"/>, which is always a <see cref="Strategy{T}"/> of that type.</summary>
    /// <exception cref="NotSupportedException">Thrown when the type, or a type it is made of, has no strategy.</exception>
    internal static IGeneratableStrategy For(Type type)
    {
        // A provider with [DefaultStrategy] gets the generated strategy for its own type, which is only right for that provider.
        var canCache = !StrategyRegistry.IsCreatingDefaults;
        if (canCache && Cache.TryGetValue(type, out var cached))
        {
            return cached;
        }

        inProgress ??= [];
        if (!inProgress.Add(type))
        {
            return Call(nameof(Later), [type]);
        }

        try
        {
            var strategy = FindProvided(type) ?? FindBuiltIn(type)
                ?? throw new NotSupportedException(
                    $"There is no strategy for type '{type}'. {StrategyRegistry.HowToGenerate(type)}");
            return canCache ? Cache.GetOrAdd(type, strategy) : strategy;
        }
        finally
        {
            inProgress.Remove(type);
        }
    }

    /// <summary>Forgets the strategies found so far, because a new registration can change them.</summary>
    internal static void Reset()
    {
        Cache.Clear();
    }

    private static IGeneratableStrategy? FindProvided(Type type)
    {
        if (StrategyRegistry.FindDefaultProvider(type) is { } defaultProvider)
        {
            var before = inProgress;
            inProgress = [];
            try
            {
                return Call(nameof(FromDefaultProvider), [type], defaultProvider);
            }
            finally
            {
                inProgress = before;
            }
        }

        if (StrategyRegistry.FindParameterStrategy(type) is { } registered)
        {
            return registered;
        }

        // The generator of the test project knows every provider, so there is nothing to search for.
        if (!type.IsDefined(typeof(GenerateStrategyAttribute), inherit: false) && StrategyRegistry.FindProvider(type) is { } generated)
        {
            return Call(nameof(FromProvider), [type], generated());
        }

        // A provider is named after its type, which only works for a type with a plain name.
        return !type.IsArray && !type.IsGenericType && StrategyProviderScanner.FindProvider(type) is { } provider
            ? Call(nameof(FromProvider), [type], Activator.CreateInstance(provider)!)
            : StrategyRegistry.FindProvider(type) is { } factory
            ? Call(nameof(FromProvider), [type], factory())
            : null;
    }

    private static IGeneratableStrategy? FindBuiltIn(Type type)
    {
        if (Simple.TryGetValue(type, out var create))
        {
            return create();
        }

        if (type.IsEnum)
        {
            return Call(nameof(Enums), [type]);
        }

        if (OfSize(type, 0, DefaultMaxSize) is { } collection)
        {
            return collection;
        }

        if (Nullable.GetUnderlyingType(type) is { } underlying)
        {
            return Call(nameof(Nullables), [underlying]);
        }

        return UnionCases(type) is { Length: > 0 } cases
            ? CreateUnion(type, cases)
            : IsBinaryInteger(type)
            ? Call(nameof(Integers), [type])
            : CollectionTypes.IsPair(type) ? Call(nameof(Pairs), type.GetGenericArguments())
            : type.IsConstructedGenericType && IsValueTuple(type.GetGenericTypeDefinition()) ? Call(nameof(Tuples), [type])
            : null;
    }

    /// <summary>The strategy for a collection with a limited number of items, or <see langword="null"/> if <paramref name="type"/> isn't a collection.</summary>
    internal static IGeneratableStrategy? OfSize(Type type, int minSize, int maxSize)
    {
        if (type.IsSZArray)
        {
            return Call(nameof(Arrays), [type.GetElementType()!], minSize, maxSize);
        }

        if (!type.IsConstructedGenericType)
        {
            return null;
        }

        var definition = type.GetGenericTypeDefinition();
        var arguments = type.GetGenericArguments();
        return definition switch
        {
            _ when CollectionTypes.Lists.Contains(definition) => Call(nameof(Lists), [arguments[0], type], minSize, maxSize),
            _ when CollectionTypes.Sets.Contains(definition) => Call(nameof(Sets), [arguments[0], type], minSize, maxSize),
            _ when CollectionTypes.SortedSets.Contains(definition) => Call(nameof(SortedSets), [Sortable(arguments[0], type), type], minSize, maxSize),
            _ when CollectionTypes.Dictionaries.Contains(definition) => Call(nameof(Dictionaries), [.. arguments, type], minSize, maxSize),
            _ when CollectionTypes.SortedDictionaries.Contains(definition) =>
                Call(nameof(SortedDictionaries), [Sortable(arguments[0], type), arguments[1], type], minSize, maxSize),
            _ => null,
        };
    }

    /// <summary>Returns <paramref name="item"/> if a sorted <paramref name="collection"/> can compare it, because adding a second one throws otherwise.</summary>
    /// <exception cref="NotSupportedException">Thrown when the type can't be compared.</exception>
    private static Type Sortable(Type item, Type collection)
    {
        return IsSortable(item)
            ? item
            : throw new NotSupportedException(
                $"There is no strategy for type '{collection}', because '{item}' has no order. It must implement IComparable<T>.");
    }

    private static bool IsSortable(Type type)
    {
        return Nullable.GetUnderlyingType(type) is { } underlying ? IsSortable(underlying)
            : type.IsConstructedGenericType && IsValueTuple(type.GetGenericTypeDefinition()) ? type.GetGenericArguments().All(IsSortable)
            : type.IsAssignableTo(typeof(IComparable)) || type.IsAssignableTo(typeof(IComparable<>).MakeGenericType(type));
    }

    private static bool IsValueTuple(Type definition)
    {
        return definition.Namespace == "System" && definition.Name.StartsWith("ValueTuple`", StringComparison.Ordinal);
    }

    private static bool IsBinaryInteger(Type type)
    {
        return type.IsValueType && Implements(type, typeof(IBinaryInteger<>)) && Implements(type, typeof(IMinMaxValue<>));
    }

    private static bool Implements(Type type, Type definition)
    {
        return type.GetInterfaces().Any(i => i.IsGenericType
            && i.GetGenericTypeDefinition() == definition
            && i.GetGenericArguments()[0] == type);
    }

    /// <summary>The constructors that a C# union has, one for each case type. By name, because .NET 10 doesn't have the attribute.</summary>
    private static ConstructorInfo[] UnionCases(Type type)
    {
        return type.CustomAttributes.Any(a => a.AttributeType.FullName == "System.Runtime.CompilerServices.UnionAttribute")
            ? [.. type.GetConstructors().Where(c => c.GetParameters().Length == 1).OrderBy(c => c.MetadataToken)]
            : [];
    }

    private static IGeneratableStrategy CreateUnion(Type type, ConstructorInfo[] constructors)
    {
        List<UnionCase> cases = [];
        foreach (var constructor in constructors)
        {
            var parameterType = constructor.GetParameters()[0].ParameterType;
            var caseType = parameterType.IsByRef ? parameterType.GetElementType()! : parameterType;
            cases.Add(new(constructor, For(caseType), Contains(caseType, type, [])));
        }

        return cases.TrueForAll(c => c.IsRecursive)
            ? throw new NotSupportedException($"Every case of union '{type}' contains the union itself, so no value can end.")
            : Call(nameof(Unions), [type], (object)cases.ToArray());
    }

    /// <summary>
    /// Whether <paramref name="type"/> can contain <paramref name="target"/>. From the types alone, because the choices of a
    /// union must be the same in every run for a seed to give the same example.
    /// </summary>
    private static bool Contains(Type type, Type target, HashSet<Type> visited)
    {
        return type == target || (visited.Add(type) && GetParts(type).Any(part => Contains(part, target, visited)));
    }

    private static IEnumerable<Type> GetParts(Type type)
    {
        if (type.GetElementType() is { } element)
        {
            return [element];
        }

        if (type.IsPrimitive || type.IsEnum || type.Namespace?.Split('.')[0] == "System")
        {
            return type.GetGenericArguments();
        }

        var parameters = type.GetConstructors().SelectMany(c => c.GetParameters()).Select(p => p.ParameterType);
        var properties = type.GetProperties(BindingFlags.Public | BindingFlags.Instance).Where(p => p.CanWrite).Select(p => p.PropertyType);
        var subtypes = type.IsAbstract ? type.Assembly.GetTypes().Where(t => t.IsSubclassOf(type)) : [];
        return [.. parameters, .. properties, .. subtypes];
    }

    // Keeps the exception type, because the runner tells a rejected example from a failed one by it.
    private static IGeneratableStrategy Call(string helper, Type[] typeArguments, params object[] arguments)
    {
        return (IGeneratableStrategy)typeof(TypeStrategies)
            .GetMethod(helper, Helpers)!
            .MakeGenericMethod(typeArguments)
            .Invoke(null, BindingFlags.DoNotWrapExceptions, null, arguments, null)!;
    }

    private static Strategy<T> FromProvider<T>(IStrategyProvider provider)
    {
        return ((IStrategyProvider<T>)provider).Create();
    }

    private static Strategy<T> FromDefaultProvider<T>(IStrategyProvider provider)
    {
        return StrategyRegistry.CreateDefault<T>(provider);
    }

    private static LaterStrategy<T> Later<T>()
    {
        return new();
    }

    private static Strategy<T> Enums<T>() where T : struct, Enum
    {
        return Strategy.Enums<T>();
    }

    private static Strategy<T> Integers<T>() where T : IBinaryInteger<T>, IMinMaxValue<T>
    {
        return Strategy.Integers<T>();
    }

    private static NullableStrategy<T> Nullables<T>() where T : struct
    {
        return new(For<T>());
    }

    private static Strategy<T[]> Arrays<T>(int minSize, int maxSize)
    {
        return Strategy.Arrays(For<T>(), minSize, maxSize);
    }

    private static Strategy<TCollection> Lists<T, TCollection>(int minSize, int maxSize)
    {
        var lists = Strategy.Lists(For<T>(), minSize, maxSize);
        return lists as Strategy<TCollection> ?? lists.Select(static list => (TCollection)CollectionTypes.FromList(typeof(TCollection), list)!);
    }

    private static Strategy<TCollection> Sets<T, TCollection>(int minSize, int maxSize)
    {
        return ToCollection<T, HashSet<T>, TCollection>(Strategy.Sets(For<T>(), minSize, maxSize));
    }

    // The sorted set itself says which items are the same. A type can compare fewer things than its Equals.
    private static Strategy<TCollection> SortedSets<T, TCollection>(int minSize, int maxSize)
    {
        return ToCollection<T, SortedSet<T>, TCollection>(new SetStrategy<T, SortedSet<T>>(For<T>(), static _ => [], minSize, maxSize));
    }

    private static Strategy<TCollection> ToCollection<T, TSet, TCollection>(Strategy<TSet> sets)
        where TSet : ISet<T>
    {
        return sets as Strategy<TCollection> ?? sets.Select(static set => (TCollection)CollectionTypes.FromSet(typeof(TCollection), set)!);
    }

    private static Strategy<TCollection> Dictionaries<TKey, TValue, TCollection>(int minSize, int maxSize)
        where TKey : notnull
    {
        return ToDictionary<TKey, TValue, Dictionary<TKey, TValue>, TCollection>(
            Strategy.Dictionaries(For<TKey>(), For<TValue>(), minSize, maxSize));
    }

    private static Strategy<TCollection> SortedDictionaries<TKey, TValue, TCollection>(int minSize, int maxSize)
        where TKey : notnull
    {
        return ToDictionary<TKey, TValue, SortedDictionary<TKey, TValue>, TCollection>(
            new DictionaryStrategy<TKey, TValue, SortedDictionary<TKey, TValue>>(For<TKey>(), For<TValue>(), static _ => [], minSize, maxSize));
    }

    private static Strategy<TCollection> ToDictionary<TKey, TValue, TDictionary, TCollection>(Strategy<TDictionary> dictionaries)
        where TKey : notnull
        where TDictionary : IDictionary<TKey, TValue>
    {
        return dictionaries as Strategy<TCollection>
            ?? dictionaries.Select(static dictionary => (TCollection)CollectionTypes.FromDictionary(typeof(TCollection), dictionary)!);
    }

    private static Strategy<KeyValuePair<TKey, TValue>> Pairs<TKey, TValue>()
    {
        return For<TKey>().Zip(For<TValue>()).Select(static pair => KeyValuePair.Create(pair.Item1, pair.Item2));
    }

    private static TupleStrategy<T> Tuples<T>()
    {
        return new([.. typeof(T).GetGenericArguments().Select(For)]);
    }

    private static UnionStrategy<T> Unions<T>(UnionCase[] cases)
    {
        return new(cases);
    }

    /// <summary>Stands in for a type inside itself, where its strategy isn't ready yet.</summary>
    private sealed class LaterStrategy<T> : Strategy<T>
    {
        private const int MaxDepth = 100;

        [ThreadStatic]
        private static int depth;

        [UnconditionalSuppressMessage("Trimming", "IL2026", Justification = "Only created by annotated code.")]
        [UnconditionalSuppressMessage("AOT", "IL3050", Justification = "Only created by annotated code.")]
        internal override T Generate(ConjectureData data)
        {
            if (depth == MaxDepth)
            {
                throw new NotSupportedException(
                    $"Type '{typeof(T)}' contains itself without an end. Write an IStrategyProvider<T> that uses Strategy.Recursive.");
            }

            depth++;
            try
            {
                return For<T>().Generate(data);
            }
            finally
            {
                depth--;
            }
        }
    }
}