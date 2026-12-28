// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Collections.Immutable;

using Conjecture.Generators;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Conjecture.Analyzers;

/// <summary>
/// Reports a <c>[StrategySize]</c> or <c>[StrategyStringLength]</c> that <c>Conjecture.Core</c> refuses when the test runs, or that a
/// type with <c>[GenerateStrategy]</c> ignores.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
internal sealed class CON120Analyzer : DiagnosticAnalyzer
{
    internal static readonly DiagnosticDescriptor Rule = new(
        id: "CON120",
        title: "[StrategySize] or [StrategyStringLength] can't work",
        messageFormat: "[{0}] {1}",
        category: "Conjecture",
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        description: "[StrategySize] needs an array, list, set or dictionary, and [StrategyStringLength] needs a string. The minimum must be 0 or more, and not above the maximum.");

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics =>
        ImmutableArray.Create(Rule);

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterSymbolAction(static c => Analyze(c, ((IPropertySymbol)c.Symbol).Type, c.Symbol), SymbolKind.Property);
        context.RegisterSymbolAction(
            static c =>
            {
                foreach (var parameter in ((IMethodSymbol)c.Symbol).Parameters)
                {
                    Analyze(c, parameter.Type, parameter);
                }
            },
            SymbolKind.Method);
    }

    private static void Analyze(SymbolAnalysisContext context, ITypeSymbol type, ISymbol symbol)
    {
        foreach (var attribute in symbol.GetAttributes())
        {
            if (attribute is { AttributeClass.Name: "StrategySizeAttribute" or "StrategyStringLengthAttribute", ConstructorArguments.Length: 2 }
                && attribute.AttributeClass.ContainingNamespace.ToDisplayString() == "Conjecture"
                && attribute.ConstructorArguments[0].Value is int min
                && attribute.ConstructorArguments[1].Value is int max
                && (FindTypeProblem(type, attribute.AttributeClass.Name) ?? FindLimitProblem(min, max)) is { } problem)
            {
                context.ReportDiagnostic(Diagnostic.Create(
                    Rule,
                    attribute.ApplicationSyntaxReference?.GetSyntax(context.CancellationToken).GetLocation() ?? symbol.Locations[0],
                    attribute.AttributeClass.Name.Replace("Attribute", ""),
                    problem));
            }
        }
    }

    private static string? FindTypeProblem(ITypeSymbol type, string attribute)
    {
        var (fits, needed) = attribute == "StrategySizeAttribute"
            ? (BuiltInTypes.IsCollection(type), "an array, list, set or dictionary")
            : (type.SpecialType == SpecialType.System_String, "a string");
        return fits || type.TypeKind is TypeKind.Error or TypeKind.TypeParameter
            ? null
            : $"needs {needed}, and not {type.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat)}";
    }

    private static string? FindLimitProblem(int min, int max)
    {
        return min < 0 ? $"has a minimum of {min}, but it can't be below 0"
            : min > max ? $"has a minimum of {min}, but a maximum of {max}"
            : null;
    }
}