// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Collections;
using System.Collections.Concurrent;
using System.Collections.Frozen;
using System.Collections.Immutable;
using System.Collections.ObjectModel;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Numerics;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Conjecture.Internal;

/// <summary>Writes values as C# expressions that make them again.</summary>
[RequiresUnreferencedCode("Reads the constructors and properties of a type, which may be trimmed.")]
internal sealed class CSharpLiteral
{
    private const int MaxDepth = 20;

    private static readonly HashSet<Type> ListInterfaces =
    [
        typeof(IEnumerable<>), typeof(IReadOnlyCollection<>), typeof(IReadOnlyList<>), typeof(ICollection<>), typeof(IList<>),
    ];

    /// <summary>Dictionaries that can only be made from another one, with the method that does it.</summary>
    private static readonly Dictionary<Type, string> DictionaryConversions = new()
    {
        [typeof(ReadOnlyDictionary<,>)] = "AsReadOnly",
        [typeof(ImmutableDictionary<,>)] = nameof(ImmutableDictionary.ToImmutableDictionary),
        [typeof(ImmutableSortedDictionary<,>)] = nameof(ImmutableSortedDictionary.ToImmutableSortedDictionary),
        [typeof(FrozenDictionary<,>)] = nameof(FrozenDictionary.ToFrozenDictionary),
    };

    private static readonly HashSet<Type> LastInFirstOut =
        [typeof(Stack<>), typeof(ConcurrentStack<>), typeof(ConcurrentBag<>), typeof(ImmutableStack<>)];

    private readonly SortedSet<string> usings = new(StringComparer.Ordinal);

    // The objects around the one that is written.
    private readonly HashSet<object> outer = new(ReferenceEqualityComparer.Instance);

    /// <summary>What the expressions need in the <c>using</c> directives of a file, such as <c>System</c> or <c>static Shop.Order</c>.</summary>
    internal IReadOnlyCollection<string> Usings => usings;

    /// <summary>Returns the short name of a type.</summary>
    internal string Name(Type type)
    {
        Use(type);
        return TypeName.Of(type);
    }

    /// <summary>Returns <see langword="null"/> when no simple expression makes the value, such as for a class that hides what it was made of.</summary>
    /// <param name="value">The value to write.</param>
    /// <param name="type">The type that the expression is assigned to.</param>
    internal string? Of(object? value, Type type)
    {
        return Of(value, type, 0);
    }

    private string? Of(object? value, Type type, int depth)
    {
        return value is null ? (type.IsValueType ? "null" : "null!")
            : depth == MaxDepth ? null
            : OfSimple(value, type) ?? OfParts(value, type, depth);
    }

    private string? OfParts(object value, Type type, int depth)
    {
        // No expression makes an object that contains itself.
        if (!outer.Add(value))
        {
            return null;
        }

        var text = value switch
        {
            _ when CollectionTypes.ArrayOf(value) is { } array => OfMemory(array, depth),
            _ when CollectionTypes.IsPair(value.GetType()) => OfObject(value, depth),
            JsonElement or JsonDocument or JsonNode => OfJson(value, type),
            ITuple tuple when value is ValueType => OfTuple(tuple, value.GetType(), depth),
            IDictionary dictionary => OfDictionary(dictionary, depth),
            IEnumerable items => OfList(items, type, depth),
            _ => OfObject(value, depth),
        };
        outer.Remove(value);
        return text;
    }

    private void Use(Type type)
    {
        if (type.IsArray)
        {
            Use(type.GetElementType()!);
            return;
        }

        // Code can't name the types behind some collections, such as those of FrozenSet<T>.
        if (ValueDisplay.IsFrameworkType(type) && !type.IsVisible)
        {
            return;
        }

        foreach (var argument in type.GetGenericArguments())
        {
            Use(argument);
        }

        if (type.DeclaringType is { } outer)
        {
            usings.Add($"static {outer.FullName!.Replace('+', '.')}");
        }
        else if (!string.IsNullOrEmpty(type.Namespace))
        {
            usings.Add(type.Namespace);
        }
    }

    private string? OfSimple(object value, Type type)
    {
        Use(value.GetType());
        return value switch
        {
            Enum constant => OfEnum(constant),
            bool b => b ? "true" : "false",
            string s => $"\"{Escape(s, '"')}\"",
            char c => $"'{Escape(c.ToString(), '\'')}'",
            double.NaN => "double.NaN",
            double.PositiveInfinity => "double.PositiveInfinity",
            double.NegativeInfinity => "double.NegativeInfinity",
            float.NaN => "float.NaN",
            float.PositiveInfinity => "float.PositiveInfinity",
            float.NegativeInfinity => "float.NegativeInfinity",
            int => Invariant(value),

            // C# has no suffix for these, so elsewhere, such as in an object, the number would be an int.
            short or ushort or byte or sbyte when (Nullable.GetUnderlyingType(type) ?? type) == value.GetType() => Invariant(value),
            short or ushort or byte or sbyte => $"({Name(value.GetType())}){Invariant(value)}",
            double => Invariant(value) + "d",
            float => Invariant(value) + "f",
            decimal => Invariant(value) + "m",
            uint => Invariant(value) + "u",
            long => Invariant(value) + "L",
            ulong => Invariant(value) + "UL",
            BigInteger => $"BigInteger.Parse(\"{Invariant(value)}\")",
            Guid => $"Guid.Parse(\"{value}\")",
            DateTime time => $"new DateTime({time.Ticks}, DateTimeKind.{time.Kind})",
            DateTimeOffset time => $"new DateTimeOffset({time.Ticks}, new TimeSpan({time.Offset.Ticks}))",
            TimeSpan time => $"new TimeSpan({time.Ticks})",
            DateOnly date => $"new DateOnly({date.Year}, {date.Month}, {date.Day})",
            TimeOnly time => $"new TimeOnly({time.Ticks})",
            Uri uri => $"new Uri(\"{Escape(uri.OriginalString, '"')}\", UriKind.RelativeOrAbsolute)",
            Version => $"new Version(\"{value}\")",
            _ => null,
        };
    }

    private static string Invariant(object number)
    {
        return ((IFormattable)number).ToString(null, CultureInfo.InvariantCulture);
    }

    private string OfEnum(Enum value)
    {
        var type = value.GetType();
        return Enum.GetName(type, value) is { } name
            ? $"{Name(type)}.{name}"
            : $"({Name(type)})({value:D})";
    }

    private string? OfTuple(ITuple tuple, Type type, int depth)
    {
        var types = ItemsOf(type);
        return tuple.Length < 2
            ? null
            : Join("(", Enumerable.Range(0, tuple.Length)
                .Select(i => Of(tuple[i], types[i], depth + 1)), ")");
    }

    /// <summary>The types of the items. From the eighth on, they are in another tuple.</summary>
    private static Type[] ItemsOf(Type tuple)
    {
        var types = tuple.GetGenericArguments();
        return types.Length < 8 ? types : [.. types[..7], .. ItemsOf(types[7])];
    }

    private string? OfDictionary(IDictionary dictionary, int depth)
    {
        var type = dictionary.GetType();
        while (!type.IsVisible && type.BaseType is { } baseType && ValueDisplay.IsFrameworkType(type))
        {
            type = baseType;
        }

        if (type.GetGenericArguments() is not [var keyType, var valueType])
        {
            return null;
        }

        var conversion = "";
        if (type.GetConstructor(Type.EmptyTypes) is null)
        {
            if (!DictionaryConversions.TryGetValue(type.GetGenericTypeDefinition(), out var method))
            {
                return null;
            }

            Use(type);
            conversion = $".{method}()";
            type = typeof(Dictionary<,>).MakeGenericType(keyType, valueType);
        }

        List<string?> entries = [];
        foreach (DictionaryEntry entry in dictionary)
        {
            var key = Of(entry.Key, keyType, depth + 1);
            var value = Of(entry.Value, valueType, depth + 1);
            entries.Add(key is null || value is null ? null : $"[{key}] = {value}");
        }

        return entries.Count == 0 ? $"new {Name(type)}(){conversion}" : Join($"new {Name(type)} {{ ", entries, " }" + conversion);
    }

    /// <summary>Writes an array, which C# converts to <see cref="Memory{T}"/>.</summary>
    private string? OfMemory(Array array, int depth)
    {
        var element = array.GetType().GetElementType()!;
        return array.Length == 0
            ? $"Array.Empty<{Name(element)}>()"
            : Join($"new {Name(array.GetType())} {{ ", array.Cast<object?>().Select(item => Of(item, element, depth + 1)), " }");
    }

    private string? OfJson(object value, Type type)
    {
        if (value is JsonElement { ValueKind: JsonValueKind.Undefined })
        {
            return "default";
        }

        Use(typeof(JsonNode));
        var text = $"(\"{Escape(JsonText.Of(value)!, '"')}\")";
        return value switch
        {
            JsonElement => $"JsonElement.Parse{text}",
            JsonDocument => $"JsonDocument.Parse{text}",
            _ when type == typeof(JsonObject) => $"JsonNode.Parse{text}!.AsObject()",
            _ when type == typeof(JsonArray) => $"JsonNode.Parse{text}!.AsArray()",
            _ when type == typeof(JsonValue) => $"JsonNode.Parse{text}!.AsValue()",
            _ => $"JsonNode.Parse{text}!",
        };
    }

    private string? OfList(IEnumerable items, Type type, int depth)
    {
        // A sequence without a known length may never end.
        var hasLength = items.GetType().GetInterfaces().Any(static i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IReadOnlyCollection<>));

        // C# can't make [a, b] into an interface of a set.
        if (type.IsConstructedGenericType && (type.GetGenericTypeDefinition() == typeof(ISet<>) || type.GetGenericTypeDefinition() == typeof(IReadOnlySet<>)))
        {
            var set = typeof(HashSet<>).MakeGenericType(type.GetGenericArguments());
            return OfList(items, set, depth) is { } elements ? $"new {Name(set)}({elements})" : null;
        }

        if ((hasLength || IsImmutableLine(type)) && (ElementOf(type) ?? ConstructorElementOf(type)) is { } element)
        {
            var expressions = items.Cast<object?>().Select(item => Of(item, element, depth + 1));
            var list = Join("[", IsLastInFirstOut(type) ? expressions.Reverse() : expressions, "]");
            return list is null || ElementOf(type) is not null ? list : $"new {Name(type)}({list})";
        }

        return null;
    }

    private static bool IsImmutableLine(Type type)
    {
        return type.IsConstructedGenericType && type.GetGenericTypeDefinition() is var definition
            && (definition == typeof(ImmutableQueue<>) || definition == typeof(ImmutableStack<>));
    }

    /// <summary>Whether the item that was added last comes first.</summary>
    private static bool IsLastInFirstOut(Type type)
    {
        return type.IsConstructedGenericType && LastInFirstOut.Contains(type.GetGenericTypeDefinition());
    }

    /// <summary>Returns the type of the elements if <paramref name="type"/> is a collection of .NET with a constructor that copies them.</summary>
    private static Type? ConstructorElementOf(Type type)
    {
        return ValueDisplay.IsFrameworkType(type) && type.GetGenericArguments() is [var element]
            && type.GetConstructors().Any(c => c.GetParameters() is [{ ParameterType: { IsConstructedGenericType: true } parameter }]
                && parameter.GetGenericArguments() is [var item] && item == element && ListInterfaces.Contains(parameter.GetGenericTypeDefinition()))
            ? element
            : null;
    }

    /// <summary>Returns the type of the elements if C# can make <paramref name="type"/> from <c>[a, b]</c>.</summary>
    private static Type? ElementOf(Type type)
    {
        return type.IsSZArray ? type.GetElementType()
            : type.GetGenericArguments() is [var element]
                && (ListInterfaces.Contains(type.GetGenericTypeDefinition())
                    || type.IsDefined(typeof(CollectionBuilderAttribute))
                    || (type.GetConstructor(Type.EmptyTypes) is not null && type.GetMethod("Add", [element]) is not null))
            ? element
            : null;
    }

    private string? OfObject(object value, int depth)
    {
        // What a type of .NET was made of often doesn't show in its properties.
        var type = value.GetType();
        if ((ValueDisplay.IsFrameworkType(type) && !CollectionTypes.IsPair(type)) || ValueDisplay.IsAnonymous(type))
        {
            return null;
        }

        var members = type.GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Where(static p => p.GetMethod is { IsPublic: true } && p.GetIndexParameters().Length == 0)
            .Select(p => new Member(p.Name, p.PropertyType, p.SetMethod is { IsPublic: true }, () => p.GetValue(value)))
            .Concat(type.GetFields(BindingFlags.Public | BindingFlags.Instance)
                .Select(f => new Member(f.Name, f.FieldType, !f.IsInitOnly, () => f.GetValue(value))))
            .ToList();

        var constructors = type.GetConstructors().Select(static c => c.GetParameters()).ToList();
        if (type.IsValueType)
        {
            constructors.Add([]);
        }

        foreach (var parameters in constructors.OrderByDescending(static p => p.Length))
        {
            var arguments = parameters.Select(p => members.Find(m => m.Type == p.ParameterType && m.Name.Equals(p.Name, StringComparison.OrdinalIgnoreCase))).ToList();
            var rest = members.Where(m => m.IsSettable && !arguments.Contains(m)).ToList();
            if (arguments.Contains(null) || (parameters.Length == 0 && HidesState(type, rest)))
            {
                continue;
            }

            var made = Join($"new {Name(type)}(", arguments.Select(a => Of(a!.Read(), a.Type, depth + 1)), ")");
            return rest.Count == 0 || made is null
                ? made
                : Join(made + " { ", rest.Select(m => Of(m.Read(), m.Type, depth + 1) is { } text ? $"{m.Name} = {text}" : null), " }");
        }

        return null;
    }

    /// <summary>Whether an object has more in it than <paramref name="settable"/>, so that setting those is not enough.</summary>
    private static bool HidesState(Type type, List<Member> settable)
    {
        for (var current = type; current is not null; current = current.BaseType)
        {
            var fields = current.GetFields(BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.DeclaredOnly);
            if (fields.Any(f => !settable.Exists(m => f.Name == m.Name || f.Name == $"<{m.Name}>k__BackingField")))
            {
                return true;
            }
        }

        return false;
    }

    private static string? Join(string start, IEnumerable<string?> parts, string end)
    {
        List<string?> all = [.. parts];
        return all.Contains(null) ? null : start + string.Join(", ", all) + end;
    }

    private static string Escape(string text, char quote)
    {
        StringBuilder escaped = new();
        foreach (var c in text)
        {
            _ = c switch
            {
                '\\' => escaped.Append(@"\\"),
                '\n' => escaped.Append(@"\n"),
                '\r' => escaped.Append(@"\r"),
                '\t' => escaped.Append(@"\t"),
                _ when c == quote => escaped.Append('\\').Append(c),
                _ when c is >= ' ' and <= '~' || char.IsLetterOrDigit(c) => escaped.Append(c),
                _ => escaped.Append(CultureInfo.InvariantCulture, $"\\u{(int)c:X4}"),
            };
        }

        return escaped.ToString();
    }

    private sealed record Member(string Name, Type Type, bool IsSettable, Func<object?> Read);
}