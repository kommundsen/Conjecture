// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System;
using System.Collections.Generic;

using Microsoft.CodeAnalysis;

namespace Conjecture.Generators;

/// <summary>
/// Says which types have a strategy without a provider of their own. <c>TypeStrategies</c> in <c>Conjecture.Core</c> finds
/// those strategies when the tests run, so the two must support the same types. Also compiled into <c>Conjecture.Analyzers</c>.
/// </summary>
internal static class BuiltInTypes
{
    private static readonly HashSet<string> Simple = new(StringComparer.Ordinal)
    {
        "System.Boolean", "System.Char", "System.String",
        "System.SByte", "System.Byte", "System.Int16", "System.UInt16", "System.Int32", "System.UInt32",
        "System.Int64", "System.UInt64", "System.Int128", "System.UInt128", "System.IntPtr", "System.UIntPtr",
        "System.Half", "System.Single", "System.Double", "System.Decimal",
        "System.DateTime", "System.DateTimeOffset", "System.DateOnly", "System.TimeOnly", "System.TimeSpan",
        "System.Guid", "System.Index", "System.Range", "System.Uri", "System.Version", "System.Text.Rune",
        "System.Net.IPAddress", "System.Net.IPEndPoint", "System.Net.Mail.MailAddress",
        "System.Numerics.BigInteger", "System.TimeZoneInfo",
        "System.Text.Json.JsonElement", "System.Text.Json.JsonDocument", "System.Text.Json.Nodes.JsonNode",
        "System.Text.Json.Nodes.JsonValue", "System.Text.Json.Nodes.JsonArray", "System.Text.Json.Nodes.JsonObject",
    };

    private static readonly HashSet<string> Generic = new(StringComparer.Ordinal)
    {
        "System.Nullable`1",
        "System.Collections.Generic.List`1",
        "System.Collections.Generic.IList`1",
        "System.Collections.Generic.ICollection`1",
        "System.Collections.Generic.IEnumerable`1",
        "System.Collections.Generic.IReadOnlyList`1",
        "System.Collections.Generic.IReadOnlyCollection`1",
        "System.Collections.Generic.HashSet`1",
        "System.Collections.Generic.ISet`1",
        "System.Collections.Generic.IReadOnlySet`1",
        "System.Collections.Generic.Dictionary`2",
        "System.Collections.Generic.IDictionary`2",
        "System.Collections.Generic.IReadOnlyDictionary`2",
        "System.Collections.Immutable.ImmutableArray`1",
        "System.Collections.Immutable.ImmutableList`1",
        "System.Collections.Generic.KeyValuePair`2",
        "System.Collections.Generic.Queue`1",
        "System.Collections.Generic.Stack`1",
        "System.Collections.Generic.LinkedList`1",
        "System.Collections.Generic.OrderedDictionary`2",
        "System.Collections.ObjectModel.Collection`1",
        "System.Collections.ObjectModel.ObservableCollection`1",
        "System.Collections.ObjectModel.ReadOnlyCollection`1",
        "System.Collections.ObjectModel.ReadOnlySet`1",
        "System.Collections.ObjectModel.ReadOnlyDictionary`2",
        "System.Collections.Concurrent.ConcurrentQueue`1",
        "System.Collections.Concurrent.ConcurrentStack`1",
        "System.Collections.Concurrent.ConcurrentBag`1",
        "System.Collections.Concurrent.ConcurrentDictionary`2",
        "System.Collections.Immutable.IImmutableList`1",
        "System.Collections.Immutable.ImmutableQueue`1",
        "System.Collections.Immutable.ImmutableStack`1",
        "System.Collections.Immutable.ImmutableHashSet`1",
        "System.Collections.Immutable.IImmutableSet`1",
        "System.Collections.Immutable.ImmutableDictionary`2",
        "System.Collections.Immutable.IImmutableDictionary`2",
        "System.Collections.Frozen.FrozenSet`1",
        "System.Collections.Frozen.FrozenDictionary`2",
        "System.Memory`1",
        "System.ReadOnlyMemory`1",
    };

    /// <summary>Collections that compare their items, or their keys.</summary>
    private static readonly HashSet<string> Sorted = new(StringComparer.Ordinal)
    {
        "System.Collections.Generic.SortedSet`1",
        "System.Collections.Generic.SortedDictionary`2",
        "System.Collections.Generic.SortedList`2",
        "System.Collections.Immutable.ImmutableSortedSet`1",
        "System.Collections.Immutable.ImmutableSortedDictionary`2",
    };

    /// <summary>Whether <paramref name="type"/> has a strategy, given which types have a provider.</summary>
    internal static bool IsSupported(ITypeSymbol type, Func<ITypeSymbol, bool> hasProvider)
    {
        return IsSupported(type, hasProvider, new(SymbolEqualityComparer.Default));
    }

    /// <summary>The types that a value of <paramref name="type"/> is made of, or <see langword="null"/> if it isn't a type made of others.</summary>
    internal static IReadOnlyList<ITypeSymbol>? GetParts(ITypeSymbol type)
    {
        return type switch
        {
            IArrayTypeSymbol { IsSZArray: true } array => [array.ElementType],
            INamedTypeSymbol { IsTupleType: true } tuple => GetElementTypes(tuple),
            INamedTypeSymbol { IsGenericType: true } named when Generic.Contains(GetMetadataName(named)) || IsSorted(named) => named.TypeArguments,
            INamedTypeSymbol named when IsUnion(named) => GetUnionCases(named),
            _ => null,
        };
    }

    /// <summary>Whether <paramref name="type"/> is an array, list, set or dictionary, so that <c>[StrategySize]</c> works for it.</summary>
    internal static bool IsCollection(ITypeSymbol type)
    {
        return type is IArrayTypeSymbol { IsSZArray: true }
            || (type is INamedTypeSymbol { IsGenericType: true, IsTupleType: false } named
                && ((Generic.Contains(GetMetadataName(named)) && named.OriginalDefinition.SpecialType != SpecialType.System_Nullable_T && named.Name != "KeyValuePair")
                    || IsSorted(named)));
    }

    /// <summary>Whether <paramref name="type"/> is a C# union, which has one public constructor for each case type.</summary>
    internal static bool IsUnion(INamedTypeSymbol type)
    {
        return (HasUnionInterface(type) || HasUnionAttribute(type)) && GetUnionCases(type).Count > 0;
    }

    // Roslyn 5.0 has no IsUnion. A `union` declaration shows the interface, but not the attribute that the compiler adds.
    private static bool HasUnionInterface(INamedTypeSymbol type)
    {
        foreach (var implemented in type.AllInterfaces)
        {
            if (implemented.Name == "IUnion" && IsInCompilerServices(implemented))
            {
                return type.TypeKind == TypeKind.Struct;
            }
        }

        return false;
    }

    private static bool HasUnionAttribute(INamedTypeSymbol type)
    {
        foreach (var attribute in type.GetAttributes())
        {
            if (attribute.AttributeClass is { Name: "UnionAttribute" } attributeClass && IsInCompilerServices(attributeClass))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsInCompilerServices(INamedTypeSymbol type)
    {
        return type.ContainingNamespace.ToDisplayString() == "System.Runtime.CompilerServices";
    }

    private static bool IsSupported(ITypeSymbol type, Func<ITypeSymbol, bool> hasProvider, HashSet<ITypeSymbol> unions)
    {
        if (hasProvider(type) || type.TypeKind == TypeKind.Enum || IsSimple(type))
        {
            return true;
        }

        if (GetParts(type) is not { } parts)
        {
            return IsBinaryInteger(type);
        }

        if (type is INamedTypeSymbol sorted && IsSorted(sorted) && !IsSortable(sorted.TypeArguments[0]))
        {
            return false;
        }

        // A union can contain itself, because its other cases end the value.
        if (type is INamedTypeSymbol named && IsUnion(named) && !unions.Add(type))
        {
            return true;
        }

        foreach (var part in parts)
        {
            if (!IsSupported(part, hasProvider, unions))
            {
                return false;
            }
        }

        return true;
    }

    private static bool IsSorted(INamedTypeSymbol type)
    {
        return Sorted.Contains(GetMetadataName(type));
    }

    /// <summary>Whether values of <paramref name="type"/> have an order. A tuple always says so, but then compares its items.</summary>
    private static bool IsSortable(ITypeSymbol type)
    {
        if (type is INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Nullable_T } nullable)
        {
            return IsSortable(nullable.TypeArguments[0]);
        }

        if (type is INamedTypeSymbol { IsTupleType: true } tuple)
        {
            return GetElementTypes(tuple).TrueForAll(IsSortable);
        }

        foreach (var implemented in type.AllInterfaces)
        {
            if (implemented.Name == "IComparable"
                && implemented.ContainingNamespace.ToDisplayString() == "System"
                && (implemented.TypeArguments.Length == 0 || IsSameOrBase(implemented.TypeArguments[0], type)))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsSameOrBase(ITypeSymbol candidate, ITypeSymbol type)
    {
        for (var current = type; current is not null; current = current.BaseType)
        {
            if (SymbolEqualityComparer.Default.Equals(candidate, current))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsSimple(ITypeSymbol type)
    {
        return type is INamedTypeSymbol { IsGenericType: false, ContainingType: null } named && Simple.Contains(GetMetadataName(named));
    }

    // The runtime also takes other numbers, by the same two interfaces.
    private static bool IsBinaryInteger(ITypeSymbol type)
    {
        return type.IsValueType && Implements(type, "IBinaryInteger") && Implements(type, "IMinMaxValue");
    }

    private static bool Implements(ITypeSymbol type, string name)
    {
        foreach (var implemented in type.AllInterfaces)
        {
            if (implemented.Name == name
                && implemented.ContainingNamespace.ToDisplayString() == "System.Numerics"
                && implemented.TypeArguments.Length == 1
                && SymbolEqualityComparer.Default.Equals(implemented.TypeArguments[0], type))
            {
                return true;
            }
        }

        return false;
    }

    private static List<ITypeSymbol> GetElementTypes(INamedTypeSymbol tuple)
    {
        List<ITypeSymbol> types = [];
        foreach (var element in tuple.TupleElements)
        {
            types.Add(element.Type);
        }

        return types;
    }

    private static List<ITypeSymbol> GetUnionCases(INamedTypeSymbol union)
    {
        List<ITypeSymbol> types = [];
        foreach (var constructor in union.InstanceConstructors)
        {
            if (constructor is { DeclaredAccessibility: Accessibility.Public, Parameters.Length: 1 })
            {
                types.Add(constructor.Parameters[0].Type);
            }
        }

        return types;
    }

    private static string GetMetadataName(INamedTypeSymbol type)
    {
        return type.ContainingNamespace is { IsGlobalNamespace: false } ns
            ? ns.ToDisplayString() + "." + type.MetadataName
            : type.MetadataName;
    }
}