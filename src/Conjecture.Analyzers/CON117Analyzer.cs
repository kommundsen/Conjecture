// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System;
using System.Collections.Immutable;
using System.Globalization;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Conjecture.Analyzers;

/// <summary>
/// Reports a <c>[StrategyRange]</c> that <c>RangeStrategies</c> in <c>Conjecture.Core</c> refuses when the test runs. Dates in the
/// wrong order, or text that isn't a date, are only found then.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
internal sealed class CON117Analyzer : DiagnosticAnalyzer
{
    internal static readonly DiagnosticDescriptor Rule = new(
        id: "CON117",
        title: "[StrategyRange] doesn't fit the type",
        messageFormat: "[StrategyRange] {0}",
        category: "Conjecture",
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        description: "[StrategyRange] needs a number, date or time, and limits that this type has. Limits for dates and times are text.");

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
            if (attribute is { AttributeClass.Name: "StrategyRangeAttribute", ConstructorArguments.Length: 2 }
                && attribute.AttributeClass.ContainingNamespace.ToDisplayString() == "Conjecture"
                && attribute.ConstructorArguments[0].Value is { } min
                && attribute.ConstructorArguments[1].Value is { } max
                && FindProblem(type, min, max) is { } problem)
            {
                context.ReportDiagnostic(Diagnostic.Create(
                    Rule,
                    attribute.ApplicationSyntaxReference?.GetSyntax(context.CancellationToken).GetLocation() ?? symbol.Locations[0],
                    problem));
            }
        }
    }

    private static string? FindProblem(ITypeSymbol type, object min, object max)
    {
        if (type is INamedTypeSymbol { OriginalDefinition.SpecialType: SpecialType.System_Nullable_T } nullable)
        {
            type = nullable.TypeArguments[0];
        }

        return type.TypeKind is TypeKind.Error or TypeKind.TypeParameter ? null
            : NumberFit.IsNumber(type) ? FindProblem(type, min) ?? FindProblem(type, max) ?? FindWrongOrder(min, max)
            : type.ToDisplayString() is not ("System.DateOnly" or "System.TimeOnly" or "System.TimeSpan" or "System.DateTime" or "System.DateTimeOffset")
                ? $"needs a number, date or time, and not {Show(type)}"
            : min is not string ? $"needs text for {Show(type)}, such as {(type.Name is "TimeOnly" or "TimeSpan" ? "\"09:30\"" : "\"2026-12-31\"")}"
            : FindTextProblem(type, min) ?? FindTextProblem(type, max);
    }

    private static string? FindTextProblem(ITypeSymbol type, object limit)
    {
        return limit is string text && TextFit.IsWrong(type, text) ? $"has {Show(limit)}, which can't be made into {Show(type)}" : null;
    }

    private static string? FindProblem(ITypeSymbol type, object limit)
    {
        return NumberFit.FindProblem(type, limit) is { } problem ? $"has {Show(limit)}, but {problem}" : null;
    }

    private static string? FindWrongOrder(object min, object max)
    {
        return ToDouble(min) > ToDouble(max) ? $"has a minimum of {Show(min)}, but a maximum of {Show(max)}" : null;
    }

    // Loses digits of large numbers, but never changes their order.
    private static double ToDouble(object limit)
    {
        return limit is string text
            ? double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var number) ? number : double.NaN
            : Convert.ToDouble(limit, CultureInfo.InvariantCulture);
    }

    private static string Show(object limit)
    {
        return limit is string text ? $"\"{text}\"" : Convert.ToString(limit, CultureInfo.InvariantCulture);
    }

    private static string Show(ITypeSymbol type)
    {
        return type.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat);
    }
}