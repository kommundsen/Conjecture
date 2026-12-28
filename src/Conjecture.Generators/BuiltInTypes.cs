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
            INamedTypeSymbol { IsGenericType: true } named when Generic.Contains(GetMetadataName(named)) => named.TypeArguments,
            INamedTypeSymbol named when IsUnion(named) => GetUnionCases(named),
            _ => null,
        };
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