// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Collections;
using System.Collections.Concurrent;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Reflection;
using System.Runtime.CompilerServices;

namespace Conjecture.Internal;

/// <summary>
/// Shows a value to a person. A registered formatter or the type's own <see cref="object.ToString"/> wins.
/// Otherwise collections show their elements, and other types show their public properties and fields.
/// </summary>
internal static class ValueDisplay
{
    private static readonly ConcurrentDictionary<Type, bool> OwnToString = new();

    private const int MaxDepth = 5;

    // A sequence without a known length may never end.
    private const int MaxSequenceLength = 100;

    // Nobody reads thousands of items, and a message of a megabyte is hard to open.
    private const int LargestFullSize = 1_000;
    private const int LongestFullText = 10_000;
    private const int ShownCharacters = 1_000;

    internal static string Format(object? value)
    {
        return Format(value, new Path(null, null, 0));
    }

    private static string Format(object? value, Path path)
    {
        if (value is null)
        {
            return "null";
        }

        try
        {
            return Format(value, value.GetType(), path);
        }
        catch (Exception ex)
        {
            // A value that can't be read must not hide the failure that the message is about.
            return $"<{ex.GetType().Name}>";
        }
    }

    private static string Format(object value, Type type, Path path)
    {
        if (FormatterRegistry.GetUntyped(type) is { } formatter)
        {
            return Try(() => formatter(value), "The formatter", () => FormatWithoutFormatter(value, type, path));
        }

        return FormatWithoutFormatter(value, type, path);
    }

    /// <summary>Code of the user can fail for the value that the message is about, so another way to show the value stands in for it.</summary>
    private static string Try(Func<string?> format, string name, Func<string> formatInstead)
    {
        try
        {
            return format() ?? "null";
        }
        catch (Exception ex)
        {
            return $"{formatInstead()} ({name} threw {TypeName.Of(ex.GetType())})";
        }
    }

    private static string FormatWithoutFormatter(object value, Type type, Path path)
    {
        if (value is ITuple tuple)
        {
            return path.IsFull
                ? "(…)"
                : $"({string.Join(", ", Enumerable.Range(0, tuple.Length).Select(i => Format(tuple[i], path.Into(value))))})";
        }

        if (value is char c)
        {
            return $"'{TextEscaper.Escape(c.ToString(), '\'')}'";
        }

        if (CollectionTypes.ArrayOf(value) is { } array)
        {
            return Format(array, path);
        }

        if (CollectionTypes.PartsOf(value) is var (key, item))
        {
            return path.IsFull ? "[…]" : $"[{Format(key, path.Into(value))}, {Format(item, path.Into(value))}]";
        }

        if ((JsonText.Of(value) ?? FormatNumberOrTime(value)) is { } text)
        {
            return text;
        }

        if (OwnToString.GetOrAdd(type, HasOwnToString))
        {
            return Try(value.ToString, nameof(ToString), () => FormatContents(value, type, path, showHidden: true));
        }

        return FormatContents(value, type, path, showHidden: false);
    }

    private static string FormatContents(object value, Type type, Path path, bool showHidden)
    {
        return value switch
        {
            IDictionary dictionary => FormatDictionary(dictionary, path),
            IEnumerable items => FormatSequence(items, IsSet(type) ? "{}" : "[]", path),
            _ when showHidden && IsFrameworkType(type) => TypeName.Of(type),
            _ => FormatMembers(value, type, path, showHidden),
        };
    }

    /// <summary>Shows the same text on every machine, and all of the value. <c>DateTime.ToString</c> leaves out parts of a second.</summary>
    private static string? FormatNumberOrTime(object value)
    {
        var format = value switch
        {
            DateTime => "yyyy-MM-ddTHH:mm:ss.FFFFFFFK",
            DateTimeOffset => "yyyy-MM-ddTHH:mm:ss.FFFFFFFzzz",
            DateOnly => "yyyy-MM-dd",
            TimeOnly => "HH:mm:ss.FFFFFFF",
            decimal or Half => null,
            _ => "",
        };
        return format == "" ? null : ((IFormattable)value).ToString(format, CultureInfo.InvariantCulture);
    }

    private static string FormatDictionary(IDictionary dictionary, Path path)
    {
        if (path.IsFull || path.Contains(dictionary))
        {
            return "{…}";
        }

        path = path.Into(dictionary);
        List<string> entries = [];
        foreach (DictionaryEntry entry in dictionary)
        {
            if (Omitted(dictionary.Count, entries.Count) is { } omitted)
            {
                entries.Add(omitted);
                break;
            }

            entries.Add($"{Format(entry.Key, path)}: {Format(entry.Value, path)}");
        }

        return $"{{{string.Join(", ", entries)}}}";
    }

    private static string FormatSequence(IEnumerable items, string brackets, Path path)
    {
        if (path.IsFull || path.Contains(items))
        {
            return $"{brackets[0]}…{brackets[1]}";
        }

        path = path.Into(items);
        List<string> elements = [];
        foreach (var item in items)
        {
            if (elements.Count == MaxSequenceLength && items is not ICollection)
            {
                elements.Add("…");
                break;
            }

            if (items is ICollection { Count: var count } && Omitted(count, elements.Count) is { } omitted)
            {
                elements.Add(omitted);
                break;
            }

            elements.Add(Format(item, path));
        }

        return $"{brackets[0]}{string.Join(", ", elements)}{brackets[1]}";
    }

    /// <summary>What stands for the rest of a large collection once <paramref name="shown"/> items are there, or <see langword="null"/> before that.</summary>
    internal static string? Omitted(int count, int shown)
    {
        return count > LargestFullSize && shown == MaxSequenceLength
            ? string.Create(CultureInfo.InvariantCulture, $"… {count - shown:N0} more")
            : null;
    }

    /// <summary>Shows a text in quotes, but only the start of a very long one.</summary>
    internal static string FormatText(string text)
    {
        var quoted = TextEscaper.Quote(text);
        if (quoted.Length <= LongestFullText)
        {
            return quoted;
        }

        var end = char.IsHighSurrogate(text[ShownCharacters - 1]) ? ShownCharacters - 1 : ShownCharacters;
        return string.Create(CultureInfo.InvariantCulture, $"{TextEscaper.Quote(text[..end])} … {text.Length - end:N0} more characters");
    }

    [UnconditionalSuppressMessage("Trimming", "IL2070", Justification = "A trimmed member is only missing from the message.")]
    private static string FormatMembers(object value, Type type, Path path, bool showHidden)
    {
        var name = IsAnonymous(type) ? "" : TypeName.Of(type) + " ";
        if (path.IsFull || path.Contains(value))
        {
            return $"{name}{{ … }}";
        }

        path = path.Into(value);
        var members = type.GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Where(static p => p.GetMethod is { IsPublic: true } && p.GetIndexParameters().Length == 0)
            .Select(p => (p.Name, Value: FormatProperty(p, value, path)))
            .Concat(type.GetFields(BindingFlags.Public | BindingFlags.Instance)
                .Select(f => (f.Name, Value: Format(f.GetValue(value), path))))
            .Select(static m => $"{m.Name} = {m.Value}")
            .ToList();
        if (members.Count == 0 && showHidden)
        {
            members = [.. HiddenFields(type).Select(f => $"{NameInSource(f)} = {Format(f.GetValue(value), path)}")];
        }

        return members.Count > 0 ? $"{name}{{ {string.Join(", ", members)} }}"
            : showHidden ? TypeName.Of(type)
            : value.ToString() ?? "null";
    }

    [UnconditionalSuppressMessage("Trimming", "IL2070", Justification = "A trimmed member is only missing from the message.")]
    [UnconditionalSuppressMessage("Trimming", "IL2075", Justification = "A trimmed member is only missing from the message.")]
    private static IEnumerable<FieldInfo> HiddenFields(Type type)
    {
        for (var current = type; current is not null && !IsFrameworkType(current); current = current.BaseType)
        {
            foreach (var field in current.GetFields(BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.DeclaredOnly))
            {
                yield return field;
            }
        }
    }

    /// <summary>The compiler names a field <c>&lt;Name&gt;k__BackingField</c> for a property, and <c>&lt;name&gt;P</c> for a parameter of the class.</summary>
    internal static string NameInSource(FieldInfo field)
    {
        return field.Name is ['<', ..] && field.Name.IndexOf('>') is > 1 and var end ? field.Name[1..end] : field.Name;
    }

    private static string FormatProperty(PropertyInfo property, object value, Path path)
    {
        try
        {
            return Format(property.GetValue(value), path);
        }
        catch (TargetInvocationException ex) when (ex.InnerException is not null)
        {
            return $"<{ex.InnerException.GetType().Name}>";
        }
    }

    /// <summary>
    /// Whether <see cref="object.ToString"/> says more than the type's name. What the compiler writes for records
    /// doesn't count, because it shows type names for collections.
    /// </summary>
    [UnconditionalSuppressMessage("Trimming", "IL2070", Justification = "ToString is never trimmed from a type that is used.")]
    private static bool HasOwnToString(Type type)
    {
        if (type.IsPrimitive || type.IsEnum || typeof(Delegate).IsAssignableFrom(type))
        {
            return true;
        }

        var method = type.GetMethod(nameof(ToString), BindingFlags.Public | BindingFlags.Instance, Type.EmptyTypes)!;
        var isDefault = method.DeclaringType == typeof(object) || method.DeclaringType == typeof(ValueType);
        var isGenerated = method.IsDefined(typeof(CompilerGeneratedAttribute)) || IsAnonymous(type);
        if (isGenerated)
        {
            return false;
        }

        // Reading the properties of a type like HttpClient or Stream can have effects.
        return !isDefault || (IsFrameworkType(type) && !typeof(IEnumerable).IsAssignableFrom(type));
    }

    internal static bool IsFrameworkType(Type type)
    {
        return type.Namespace is { } ns
            && (ns == "System" || ns.StartsWith("System.", StringComparison.Ordinal) || ns.StartsWith("Microsoft.", StringComparison.Ordinal));
    }

    /// <summary>Whether the type comes from .NET, or from the compiler for a method with <c>yield</c>.</summary>
    internal static bool IsFrameworkOrGenerated(Type type)
    {
        return IsFrameworkType(type) || type.IsArray || type.IsDefined(typeof(CompilerGeneratedAttribute));
    }

    internal static bool IsAnonymous(Type type)
    {
        return type.IsDefined(typeof(CompilerGeneratedAttribute)) && type.Name.Contains("AnonymousType", StringComparison.Ordinal);
    }

    [UnconditionalSuppressMessage("Trimming", "IL2070", Justification = "Without the interface, a set is only shown with other brackets.")]
    internal static bool IsSet(Type type)
    {
        return type.GetInterfaces().Any(static i => i.IsGenericType
            && (i.GetGenericTypeDefinition() == typeof(ISet<>) || i.GetGenericTypeDefinition() == typeof(IReadOnlySet<>)));
    }

    /// <summary>The values around the one that is shown, from the inside out. An object can contain itself, such as an order with a customer with orders.</summary>
    private sealed record Path(object? Value, Path? Outer, int Depth)
    {
        internal bool IsFull => Depth == MaxDepth;

        internal Path Into(object value)
        {
            return new(value, this, Depth + 1);
        }

        internal bool Contains(object value)
        {
            for (var current = this; current is not null; current = current.Outer)
            {
                if (ReferenceEquals(current.Value, value))
                {
                    return true;
                }
            }

            return false;
        }
    }
}
