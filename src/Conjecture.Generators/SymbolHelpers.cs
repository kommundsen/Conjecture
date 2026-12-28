// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Collections.Generic;

using Microsoft.CodeAnalysis;

namespace Conjecture.Generators;

internal static class SymbolHelpers
{
    /// <summary>The type name that <see cref="ProviderRegistry"/> uses as its key.</summary>
    internal static readonly SymbolDisplayFormat TypeNameFormat = new(
        globalNamespaceStyle: SymbolDisplayGlobalNamespaceStyle.Omitted,
        typeQualificationStyle: SymbolDisplayTypeQualificationStyle.NameAndContainingTypesAndNamespaces,
        genericsOptions: SymbolDisplayGenericsOptions.IncludeTypeParameters,
        miscellaneousOptions: SymbolDisplayMiscellaneousOptions.ExpandNullable);

    /// <summary>Returns <see langword="true"/> if <paramref name="symbol"/> carries <c>[GenerateStrategy]</c>.</summary>
    internal static bool HasGenerateStrategyAttribute(INamedTypeSymbol symbol)
    {
        return HasAttribute(symbol, "GenerateStrategyAttribute");
    }

    /// <summary>Whether <paramref name="symbol"/> has an attribute with this name, in the namespace <paramref name="ns"/> if that isn't <see langword="null"/>.</summary>
    internal static bool HasAttribute(ISymbol symbol, string name, string? ns = "Conjecture")
    {
        foreach (var attribute in symbol.GetAttributes())
        {
            if (attribute.AttributeClass is { } type && type.Name == name && (ns is null || type.ContainingNamespace.ToDisplayString() == ns))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Returns <see langword="true"/> if <paramref name="type"/> carries <c>[GenerateStrategy]</c> or <paramref name="registry"/> has its provider.</summary>
    internal static bool HasProvider(ITypeSymbol type, IReadOnlyDictionary<string, string>? registry)
    {
        // The generator skips a union, because its cases already say how to make one.
        return (type is INamedTypeSymbol named && HasGenerateStrategyAttribute(named) && !BuiltInTypes.IsUnion(named))
            || registry?.ContainsKey(type.ToDisplayString(TypeNameFormat)) == true;
    }
}