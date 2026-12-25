// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Linq;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Conjecture.Analyzers;

internal static class PropertyTestHelper
{
    internal static bool HasPropertyTestAttribute(MethodDeclarationSyntax method, SemanticModel model)
    {
        var markerInterface =
            model.Compilation.GetTypeByMetadataName("Conjecture.IPropertyTest");

        foreach (var attrList in method.AttributeLists)
        {
            foreach (var attr in attrList.Attributes)
            {
                var info = model.GetSymbolInfo(attr);
                var symbol = info.Symbol ?? info.CandidateSymbols.FirstOrDefault();
                var attrType = symbol?.ContainingType;

                if (attrType is not null && markerInterface is not null)
                {
                    foreach (var iface in attrType.AllInterfaces)
                    {
                        if (SymbolEqualityComparer.Default.Equals(iface, markerInterface))
                        {
                            return true;
                        }
                    }
                }
                else if (attrType?.Name == "PropertyTestAttribute")
                {
                    return true;
                }

                // Fallback: match by name when the type is not fully resolvable
                var name = attr.Name.ToString();
                if (name is "PropertyTest" or "PropertyTestAttribute")
                {
                    return true;
                }
            }
        }

        return false;
    }

    internal static bool HasMSTestPropertyTestAttribute(MethodDeclarationSyntax method, SemanticModel model)
    {
        return method.AttributeLists
            .SelectMany(static list => list.Attributes)
            .Select(attr => model.GetSymbolInfo(attr).Symbol?.ContainingType)
            .Any(static type => type is { Name: "PropertyTestAttribute", BaseType.Name: "TestMethodAttribute" });
    }

    internal static bool HasFromAttribute(ParameterSyntax parameter, SemanticModel model)
    {
        foreach (var attrList in parameter.AttributeLists)
        {
            foreach (var attr in attrList.Attributes)
            {
                var info = model.GetSymbolInfo(attr);
                var symbol = info.Symbol ?? info.CandidateSymbols.FirstOrDefault();
                if (symbol?.ContainingType?.MetadataName == "FromAttribute`1")
                {
                    return true;
                }

                // Fallback: name-based when attribute is unresolvable
                var name = attr.Name.ToString();
                if (name.StartsWith("From<", System.StringComparison.Ordinal) || name == "From")
                {
                    return true;
                }
            }
        }

        return false;
    }

    internal static bool HasGenerateStrategyAttribute(ITypeSymbol typeSymbol)
    {
        foreach (var attr in typeSymbol.GetAttributes())
        {
            var attrClass = attr.AttributeClass;
            if (attrClass?.Name is "GenerateStrategyAttribute" &&
                attrClass.ContainingNamespace?.ToDisplayString() == "Conjecture")
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Returns the unqualified type name of <c>T</c> in a <c>[From&lt;T&gt;]</c> attribute,
    /// or <see langword="null"/> if no such attribute is present.
    /// </summary>
    internal static string? TryGetFromStrategyTypeName(ParameterSyntax parameter)
    {
        foreach (var attrList in parameter.AttributeLists)
        {
            foreach (var attr in attrList.Attributes)
            {
                var name = attr.Name.ToString();
                if (name.StartsWith("From<", System.StringComparison.Ordinal) && name.EndsWith(">"))
                {
                    return name.Substring(5, name.Length - 6);
                }
            }
        }

        return null;
    }
}