// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Collections.Immutable;
using System.Linq;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Conjecture.Analyzers;

/// <summary>
/// Reports an <c>[Example]</c> that <c>AttributeValue</c> in <c>Conjecture.Core</c> refuses when the test runs. Text that isn't
/// a date is only found then.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
internal sealed class CON116Analyzer : DiagnosticAnalyzer
{
    internal static readonly DiagnosticDescriptor Rule = new(
        id: "CON116",
        title: "[Example] doesn't fit the parameters",
        messageFormat: "[Example] {0}",
        category: "Conjecture",
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        description: "[Example] needs one argument for each parameter, of a type that can be made into the type of the parameter.");

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics =>
        ImmutableArray.Create(Rule);

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterSymbolAction(AnalyzeMethod, SymbolKind.Method);
    }

    private static void AnalyzeMethod(SymbolAnalysisContext context)
    {
        var method = (IMethodSymbol)context.Symbol;
        foreach (var attribute in method.GetAttributes())
        {
            if (attribute is { AttributeClass.Name: "ExampleAttribute", ConstructorArguments.Length: 1 }
                && attribute.AttributeClass.ContainingNamespace.ToDisplayString() == "Conjecture"
                && attribute.ConstructorArguments[0].Kind == TypedConstantKind.Array
                && FindProblem(context.Compilation, GetArguments(attribute), method.Parameters) is { } problem)
            {
                context.ReportDiagnostic(Diagnostic.Create(
                    Rule,
                    attribute.ApplicationSyntaxReference?.GetSyntax(context.CancellationToken).GetLocation() ?? method.Locations[0],
                    problem));
            }
        }
    }

    /// <summary>What <c>ExampleAttribute.Arguments</c> has.</summary>
    private static TypedConstant?[] GetArguments(AttributeData attribute)
    {
        // The constructor for an array of strings takes one argument. [Example(null)] is one null.
        var arguments = attribute.ConstructorArguments[0];
        return arguments.IsNull ? [null]
            : attribute.AttributeConstructor?.Parameters[0].Type is IArrayTypeSymbol { ElementType.SpecialType: SpecialType.System_String } ? [arguments]
            : [.. arguments.Values.Select(static TypedConstant? (value) => value)];
    }

    private static string? FindProblem(Compilation compilation, TypedConstant?[] given, ImmutableArray<IParameterSymbol> parameters)
    {
        // The arguments can also be the items of a single collection.
        if (parameters.Length == 1 && GetElementType(parameters[0].Type) is { } element
            && !(given.Length == 1 && (given[0] is not { IsNull: false } value || value.Kind == TypedConstantKind.Array)))
        {
            return given.All(item => Fits(compilation, item, element)) ? null : $"has an item that can't be made into {Show(element)}";
        }

        if (given.Length != parameters.Length)
        {
            return $"has {Count(given.Length, "argument")}, but the property has {Count(parameters.Length, "parameter")}";
        }

        for (var i = 0; i < given.Length; i++)
        {
            if (!Fits(compilation, given[i], parameters[i].Type))
            {
                return $"has {given[i]?.ToCSharpString() ?? "null"} for parameter '{parameters[i].Name}', which can't be made into {Show(parameters[i].Type)}";
            }
        }

        return null;
    }

    private static bool Fits(Compilation compilation, TypedConstant? constant, ITypeSymbol type)
    {
        if (type.TypeKind is TypeKind.Error or TypeKind.TypeParameter || constant is { Kind: TypedConstantKind.Error })
        {
            return true;
        }

        var isNullable = type is INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Nullable_T };
        if (constant is not { IsNull: false, Type: { } given } value)
        {
            return isNullable || !type.IsValueType;
        }

        var target = isNullable ? ((INamedTypeSymbol)type).TypeArguments[0] : type;
        return value.Kind == TypedConstantKind.Array && GetElementType(target) is { } element ? value.Values.All(item => Fits(compilation, item, element))
            : IsSubtype(compilation.ClassifyConversion(given, target))
                || (value is { Kind: TypedConstantKind.Primitive, Value: { } primitive } && primitive is not bool && NumberFit.IsNumber(target)
                    ? NumberFit.FindProblem(target, primitive) is null
                    : HasConversion(given, target));
    }

    private static bool HasConversion(ITypeSymbol given, ITypeSymbol target)
    {
        return given.SpecialType switch
        {
            SpecialType.System_String => Implements(target, "IParsable`1") || target.ToDisplayString() == "System.Uri",
            SpecialType.System_Single or SpecialType.System_Double => Implements(target, "INumberBase`1"),
            SpecialType.System_Char or (>= SpecialType.System_SByte and <= SpecialType.System_UInt64) =>
                target.TypeKind == TypeKind.Enum || Implements(target, "INumberBase`1"),
            _ => false,
        };
    }

    // Other implicit conversions, such as an operator of the target, are only for C#.
    private static bool IsSubtype(Conversion conversion)
    {
        return conversion.IsIdentity || (conversion.IsImplicit && (conversion.IsReference || conversion.IsBoxing));
    }

    private static bool Implements(ITypeSymbol type, string interfaceName)
    {
        return type.AllInterfaces.Any(i => i.MetadataName == interfaceName
            && i.TypeArguments.Length == 1
            && SymbolEqualityComparer.Default.Equals(i.TypeArguments[0], type)
            && i.ContainingNamespace.ToDisplayString() is "System" or "System.Numerics");
    }

    private static ITypeSymbol? GetElementType(ITypeSymbol type)
    {
        return type is IArrayTypeSymbol { IsSZArray: true } array ? array.ElementType
            : type is INamedTypeSymbol { TypeArguments.Length: 1 } named
                && named.ContainingNamespace.ToDisplayString() is "System.Collections.Generic" or "System.Collections.Immutable" ? named.TypeArguments[0]
            : null;
    }

    private static string Count(int count, string noun)
    {
        return $"{count} {noun}{(count == 1 ? "" : "s")}";
    }

    private static string Show(ITypeSymbol type)
    {
        return type.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat);
    }
}