// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Reflection;
using System.Runtime.CompilerServices;

namespace Conjecture.Internal;

/// <summary>
/// The names that the code gives the items of a tuple. The tuple itself doesn't have them: C# puts them in an attribute on the
/// parameter, property or field.
/// </summary>
internal sealed class TupleNames
{
    // The eighth item and those after it are in another tuple.
    private const int MostItems = 7;

    private readonly (string? Name, TupleNames? Names)[] items;

    private TupleNames((string? Name, TupleNames? Names)[] items)
    {
        this.items = items;
    }

    /// <summary>The names in <paramref name="type"/>, which <paramref name="member"/> has, or <see langword="null"/> if it is no tuple or has no names.</summary>
    internal static TupleNames? Of(ICustomAttributeProvider member, Type type)
    {
        if (member.GetCustomAttributes(typeof(TupleElementNamesAttribute), inherit: false) is not [TupleElementNamesAttribute attribute])
        {
            return null;
        }

        Queue<string?> names = new(attribute.TransformNames);
        return Read(type.IsByRef ? type.GetElementType()! : type, names);
    }

    /// <summary>The name of an item such as <c>Item1</c>, and the names in it.</summary>
    internal (string Name, TupleNames? Names)? Find(string item)
    {
        return item.StartsWith("Item", StringComparison.Ordinal) && int.TryParse(item.AsSpan(4), out var number) && number > 0 && number <= items.Length
            ? (items[number - 1].Name ?? item, items[number - 1].Names)
            : null;
    }

    /// <summary>Reads the names in the order of the attribute: those of a tuple, and then those in each of its items.</summary>
    private static TupleNames? Read(Type type, Queue<string?> names)
    {
        if (type.HasElementType)
        {
            _ = Read(type.GetElementType()!, names);
            return null;
        }

        var own = Enumerable.Range(0, CountItems(type)).Select(_ => names.TryDequeue(out var name) ? name : null).ToList();
        var inner = type.GetGenericArguments().Select(argument => Read(argument, names)).ToList();
        return own.Count > 0 ? new([.. own.Zip([.. inner.Take(MostItems), .. inner.ElementAtOrDefault(MostItems)?.items.Select(static item => item.Names) ?? []])])
            : Nullable.GetUnderlyingType(type) is not null ? inner[0]
            : null;
    }

    private static int CountItems(Type type)
    {
        var arguments = type.GetGenericArguments();
        return !type.IsValueType || !type.IsAssignableTo(typeof(ITuple)) ? 0
            : arguments.Length <= MostItems ? arguments.Length
            : MostItems + CountItems(arguments[MostItems]);
    }
}
