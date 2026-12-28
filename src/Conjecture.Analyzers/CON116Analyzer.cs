// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System;
using System.Collections.Immutable;
using System.Linq;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Conjecture.Analyzers;

/// <summary>
/// Reports an <c>[Example]</c> or <c>[ExamplesFromMethod]</c> that <c>Conjecture.Core</c> refuses when the test runs. Some
/// text that isn't of the type is only found then, such as an address.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
internal sealed class CON116Analyzer : DiagnosticAnalyzer
{
    internal static readonly DiagnosticDescriptor Rule = new(
        id: "CON116",
        title: "Example doesn't fit the parameters",
        messageFormat: "[{0}] {1}",
        category: "Conjecture",
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        description: "[Example] needs one argument for each parameter, of a type that can be made into the type of the parameter. [ExamplesFromMethod] needs the name of a static method without parameters, in the same class. It returns an IEnumerable<T> of the type of the parameter, or of tuples if there are several.");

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
            if (attribute is not { AttributeClass: { } attributeClass, ConstructorArguments.Length: 1 }
                || attributeClass.ContainingNamespace?.ToDisplayString() != "Conjecture")
            {
                continue;
            }

            var argument = attribute.ConstructorArguments[0];
            var problem = attributeClass.Name switch
            {
                "ExampleAttribute" when argument.Kind == TypedConstantKind.Array => FindProblem(context.Compilation, GetArguments(attribute), method.Parameters),
                "ExamplesFromMethodAttribute" when argument.Value is string name => FindMethodProblem(context.Compilation, method, name),
                _ => null,
            };
            if (problem is not null)
            {
                context.ReportDiagnostic(Diagnostic.Create(
                    Rule,
                    attribute.ApplicationSyntaxReference?.GetSyntax(context.CancellationToken).GetLocation() ?? method.Locations[0],
                    attributeClass.Name.Substring(0, attributeClass.Name.Length - "Attribute".Length),
                    problem));
            }
        }
    }

    private static string? FindMethodProblem(Compilation compilation, IMethodSymbol property, string name)
    {
        var (method, problem) = NamedMethod.Find(property.ContainingType, name);
        if (method is null)
        {
            return $"can't be used, because {problem}";
        }

        var parameters = property.Parameters;
        return method.ReturnType.TypeKind == TypeKind.Error
                || GetItemTypes(method.ReturnType).Any(item => GivesArguments(compilation, item, parameters)) ? null
            : parameters.Length == 0 ? "needs a property with parameters"
            : $"can't be used, because '{name}' returns {Show(method.ReturnType)} and not IEnumerable<{Describe(parameters)}>";
    }

    private static ImmutableArray<ITypeSymbol> GetItemTypes(ITypeSymbol type)
    {
        return [.. type.AllInterfaces.Concat(type is INamedTypeSymbol named ? [named] : [])
            .Where(static i => i.OriginalDefinition.SpecialType == SpecialType.System_Collections_Generic_IEnumerable_T)
            .Select(static i => i.TypeArguments[0])];
    }

    private static bool GivesArguments(Compilation compilation, ITypeSymbol item, ImmutableArray<IParameterSymbol> parameters)
    {
        // A property with one parameter can take a tuple.
        ImmutableArray<ITypeSymbol> given = parameters.Length == 1 ? [item]
            : item is INamedTypeSymbol { IsTupleType: true } tuple ? [.. tuple.TupleElements.Select(static element => element.Type)]
            : [];
        return item.TypeKind == TypeKind.Error
            || (given.Length > 0 && given.Length == parameters.Length
                && given.Zip(parameters, (type, parameter) => CanHold(compilation, type, parameter.Type)).All(static fits => fits));
    }

    // C# makes other implicit conversions than reflection does, such as from int to long.
    private static bool CanHold(Compilation compilation, ITypeSymbol given, ITypeSymbol type)
    {
        return given.TypeKind == TypeKind.Error || type.TypeKind is TypeKind.Error or TypeKind.TypeParameter
            || IsSubtype(compilation.ClassifyConversion(given, type))
            || (type is INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Nullable_T } nullable
                && SymbolEqualityComparer.Default.Equals(nullable.TypeArguments[0], given));
    }

    private static string Describe(ImmutableArray<IParameterSymbol> parameters)
    {
        return parameters.Length == 1
            ? Show(parameters[0].Type)
            : $"({string.Join(", ", parameters.Select(static parameter => $"{Show(parameter.Type)} {parameter.Name}"))})";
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
                    : HasConversion(given, target) && !(value.Value is string text && TextFit.IsWrong(target, text)));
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
                && (named.ContainingNamespace.ToDisplayString().StartsWith("System.Collections.", StringComparison.Ordinal) || IsMemory(named)) ? named.TypeArguments[0]
            : null;
    }

    private static bool IsMemory(INamedTypeSymbol type)
    {
        return type.MetadataName is "Memory`1" or "ReadOnlyMemory`1" && type.ContainingNamespace.ToDisplayString() == "System";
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