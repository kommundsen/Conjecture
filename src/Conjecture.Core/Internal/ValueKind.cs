// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Collections;
using System.Collections.Concurrent;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Numerics;
using System.Reflection;

namespace Conjecture.Internal;

/// <summary>What kind of value an argument is, such as an empty list or a large number.</summary>
/// <param name="Order">Where the kind comes in a list of kinds.</param>
/// <param name="Name">What to call it.</param>
/// <param name="Number">The value itself if it is a finite number, or its size.</param>
/// <param name="Unit">What a size counts, such as <c>items</c>.</param>
/// <param name="Moment">The value itself if it is a date, time or duration. The summary shows the first and the last.</param>
/// <param name="IsRange">Whether the name is a range of numbers. The summary shows the smallest and largest that came up instead.</param>
internal readonly record struct ValueKind(
    int Order, string Name, double? Number = null, string? Unit = null, IComparable? Moment = null, bool IsRange = false)
{
    private static readonly ConcurrentDictionary<Type, PropertyInfo?> CountProperties = new();

    /// <summary>A value that there is nothing to say about.</summary>
    internal static ValueKind Other { get; } = new(int.MaxValue, "other");

    internal static ValueKind Of(object? value)
    {
        return value switch
        {
            null => new(0, "null"),
            bool flag => new(1, flag ? "true" : "false"),
            Enum member => new(1, member.ToString()),
            string text => OfSize(text.Length, "character"),
            ICollection items => OfSize(items.Count, "item"),
            sbyte or byte or short or ushort or int or uint or long or ulong => OfWhole(Convert.ToDouble(value, CultureInfo.InvariantCulture)),
            Int128 number => OfWhole((double)number),
            UInt128 number => OfWhole((double)number),
            BigInteger number => OfWhole((double)number),
            double number => OfFraction(number),
            float number => OfFraction(number),
            Half number => OfFraction((double)number),
            decimal number => OfFraction((double)number),
            DateTime or DateTimeOffset or DateOnly or TimeOnly or TimeSpan => new(1, value.GetType().Name, Moment: (IComparable)value),
            IEnumerable => CountOf(value) is { } count ? OfSize(count, "item") : Other,
            _ => Other,
        };
    }

    private static ValueKind OfSize(int size, string unit)
    {
        return size switch
        {
            0 => new(1, "empty"),
            1 => new(2, $"1 {unit}"),
            <= 5 => new(3, $"2 to 5 {unit}s", size, $"{unit}s"),
            _ => new(4, "more", size, $"{unit}s"),
        };
    }

    private static ValueKind OfWhole(double number)
    {
        return number switch
        {
            < -1000 => new(1, "below -1000", number),
            < 0 => new(2, "-1000 to -1", number, IsRange: true),
            0 => new(3, "0", number),
            <= 1000 => new(4, "1 to 1000", number, IsRange: true),
            _ => new(5, "above 1000", number),
        };
    }

    private static ValueKind OfFraction(double number)
    {
        return number switch
        {
            _ when !double.IsFinite(number) => new(6, "NaN or infinite"),
            < -1000 => new(1, "below -1000", number),
            < 0 => new(2, "-1000 to 0", number, IsRange: true),
            0 => new(3, "0", number),
            <= 1000 => new(4, "0 to 1000", number, IsRange: true),
            _ => new(5, "above 1000", number),
        };
    }

    /// <summary>The size of a collection that only has a generic <c>Count</c>, such as a <see cref="HashSet{T}"/>.</summary>
    private static int? CountOf(object items)
    {
        try
        {
            return (int?)CountProperties.GetOrAdd(items.GetType(), FindCount)?.GetValue(items);
        }
        catch (TargetInvocationException)
        {
            // Describing a value must not fail the test.
            return null;
        }
    }

    [UnconditionalSuppressMessage("Trimming", "IL2070", Justification = "Without the interface, the size is only missing from the output.")]
    [UnconditionalSuppressMessage("Trimming", "IL2075", Justification = "Without the interface, the size is only missing from the output.")]
    private static PropertyInfo? FindCount(Type type)
    {
        return Array.Find(
                type.GetInterfaces(),
                static i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IReadOnlyCollection<>))
            ?.GetProperty(nameof(IReadOnlyCollection<>.Count));
    }
}