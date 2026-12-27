// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Collections;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Numerics;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text;

namespace Conjecture.Internal;

/// <summary>Writes values as C# expressions that make them again.</summary>
[RequiresUnreferencedCode("Reads the constructors and properties of a type, which may be trimmed.")]
internal sealed class CSharpLiteral
{
    // An object can contain itself.
    private const int MaxDepth = 20;

    private static readonly HashSet<Type> ListInterfaces =
    [
        typeof(IEnumerable<>), typeof(IReadOnlyCollection<>), typeof(IReadOnlyList<>), typeof(ICollection<>), typeof(IList<>),
    ];

    private readonly SortedSet<string> usings = new(StringComparer.Ordinal);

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
            : OfSimple(value) ?? value switch
            {
                ITuple tuple when value is ValueType => OfTuple(tuple, value.GetType(), depth),
                IDictionary dictionary => OfDictionary(dictionary, depth),
                IEnumerable items => OfList(items, type, depth),
                _ => OfObject(value, depth),
            };
    }

    private void Use(Type type)
    {
        if (type.IsArray)
        {
            Use(type.GetElementType()!);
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

    private string? OfSimple(object value)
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
            int or short or ushort or byte or sbyte => Invariant(value),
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
        var types = type.GetGenericArguments();
        return tuple.Length < 2
            ? null
            : Join("(", Enumerable.Range(0, tuple.Length)
                .Select(i => Of(tuple[i], i < 7 ? types[i] : tuple[i]?.GetType() ?? typeof(object), depth + 1)), ")");
    }

    private string? OfDictionary(IDictionary dictionary, int depth)
    {
        var type = dictionary.GetType();
        if (type.GetGenericArguments() is not [var keyType, var valueType] || type.GetConstructor(Type.EmptyTypes) is null)
        {
            return null;
        }

        List<string?> entries = [];
        foreach (DictionaryEntry entry in dictionary)
        {
            var key = Of(entry.Key, keyType, depth + 1);
            var value = Of(entry.Value, valueType, depth + 1);
            entries.Add(key is null || value is null ? null : $"[{key}] = {value}");
        }

        return entries.Count == 0 ? $"new {Name(type)}()" : Join($"new {Name(type)} {{ ", entries, " }");
    }

    private string? OfList(IEnumerable items, Type type, int depth)
    {
        // A sequence without a known length may never end.
        var hasLength = items.GetType().GetInterfaces().Any(static i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IReadOnlyCollection<>));
        return hasLength && ElementOf(type) is { } element
            ? Join("[", items.Cast<object?>().Select(item => Of(item, element, depth + 1)), "]")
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
        if (ValueDisplay.IsFrameworkType(type) || ValueDisplay.IsAnonymous(type))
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
