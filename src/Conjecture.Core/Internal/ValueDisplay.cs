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

    internal static string Format(object? value)
    {
        return Format(value, 0);
    }

    private static string Format(object? value, int depth)
    {
        if (value is null)
        {
            return "null";
        }

        try
        {
            return Format(value, value.GetType(), depth);
        }
        catch (Exception ex)
        {
            // A value that can't be read must not hide the failure that the message is about.
            return $"<{ex.GetType().Name}>";
        }
    }

    private static string Format(object value, Type type, int depth)
    {
        if (FormatterRegistry.GetUntyped(type) is { } formatter)
        {
            return formatter(value);
        }

        if (value is ITuple tuple)
        {
            return depth == MaxDepth
                ? "(…)"
                : $"({string.Join(", ", Enumerable.Range(0, tuple.Length).Select(i => Format(tuple[i], depth + 1)))})";
        }

        if (value is char c)
        {
            return $"'{TextEscaper.Escape(c.ToString(), '\'')}'";
        }

        if (FormatNumberOrTime(value) is { } text)
        {
            return text;
        }

        if (OwnToString.GetOrAdd(type, HasOwnToString))
        {
            return value.ToString() ?? "null";
        }

        return value switch
        {
            IDictionary dictionary => FormatDictionary(dictionary, depth),
            IEnumerable items => FormatSequence(items, IsSet(type) ? "{}" : "[]", depth),
            _ => FormatMembers(value, type, depth),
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

    private static string FormatDictionary(IDictionary dictionary, int depth)
    {
        if (depth == MaxDepth)
        {
            return "{…}";
        }

        List<string> entries = [];
        foreach (DictionaryEntry entry in dictionary)
        {
            entries.Add($"{Format(entry.Key, depth + 1)}: {Format(entry.Value, depth + 1)}");
        }

        return $"{{{string.Join(", ", entries)}}}";
    }

    private static string FormatSequence(IEnumerable items, string brackets, int depth)
    {
        if (depth == MaxDepth)
        {
            return $"{brackets[0]}…{brackets[1]}";
        }

        List<string> elements = [];
        foreach (var item in items)
        {
            if (elements.Count == MaxSequenceLength && items is not ICollection)
            {
                elements.Add("…");
                break;
            }

            elements.Add(Format(item, depth + 1));
        }

        return $"{brackets[0]}{string.Join(", ", elements)}{brackets[1]}";
    }

    [UnconditionalSuppressMessage("Trimming", "IL2070", Justification = "A trimmed member is only missing from the message.")]
    private static string FormatMembers(object value, Type type, int depth)
    {
        var name = IsAnonymous(type) ? "" : TypeName.Of(type) + " ";
        if (depth == MaxDepth)
        {
            return $"{name}{{ … }}";
        }

        var members = type.GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Where(static p => p.GetMethod is { IsPublic: true } && p.GetIndexParameters().Length == 0)
            .Select(p => (p.Name, Value: FormatProperty(p, value, depth)))
            .Concat(type.GetFields(BindingFlags.Public | BindingFlags.Instance)
                .Select(f => (f.Name, Value: Format(f.GetValue(value), depth + 1))))
            .Select(static m => $"{m.Name} = {m.Value}")
            .ToList();
        return members.Count == 0 ? value.ToString() ?? "null" : $"{name}{{ {string.Join(", ", members)} }}";
    }

    private static string FormatProperty(PropertyInfo property, object value, int depth)
    {
        try
        {
            return Format(property.GetValue(value), depth + 1);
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
}