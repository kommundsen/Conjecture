// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Collections.Immutable;
using System.Linq;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Conjecture.Analyzers;

/// <summary>
/// Reports a <c>[From]</c> or <c>[FromMethod]</c> that <c>SharedParameterStrategyResolver</c> refuses when the test runs, and two attributes
/// that both choose the values of one parameter or property.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
internal sealed class CON115Analyzer : DiagnosticAnalyzer
{
    internal static readonly DiagnosticDescriptor Rule = new(
        id: "CON115",
        title: "Parameter has no strategy of its type",
        messageFormat: "The strategy for parameter '{0}' can't be used, because {1}",
        category: "Conjecture",
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        description: "[From<TProvider>] needs a provider for the type of the parameter. [FromMethod] needs the name of a static method without parameters, in the same class, that returns a Strategy<T> for that type. Only one attribute can choose the values: [From<TProvider>], [FromMethod], [StrategyRange], [StrategyRegex] or [StrategyStringLength].");

    private static readonly ImmutableHashSet<string> Choosers = ImmutableHashSet.Create(
        "FromAttribute`1", "FromMethodAttribute", "StrategyRangeAttribute", "StrategyRegexAttribute", "StrategyStringLengthAttribute");

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics =>
        ImmutableArray.Create(Rule);

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterSymbolAction(AnalyzeMethod, SymbolKind.Method);
        context.RegisterSymbolAction(static context => ReportSecondChooser(context, context.Symbol), SymbolKind.Property);
    }

    private static void AnalyzeMethod(SymbolAnalysisContext context)
    {
        var method = (IMethodSymbol)context.Symbol;
        foreach (var parameter in method.Parameters)
        {
            ReportSecondChooser(context, parameter);
            foreach (var attribute in parameter.GetAttributes())
            {
                if (FindProblem(context.Compilation, method, parameter.Type, attribute) is { } problem)
                {
                    context.ReportDiagnostic(Diagnostic.Create(
                        Rule,
                        attribute.ApplicationSyntaxReference?.GetSyntax(context.CancellationToken).GetLocation() ?? parameter.Locations[0],
                        parameter.Name,
                        problem));
                }
            }
        }
    }

    private static void ReportSecondChooser(SymbolAnalysisContext context, ISymbol target)
    {
        var choosers = target.GetAttributes()
            .Where(static a => a.AttributeClass is { } type && Choosers.Contains(type.MetadataName) && type.ContainingNamespace?.ToDisplayString() == "Conjecture")
            .ToList();
        if (choosers.Count > 1)
        {
            context.ReportDiagnostic(Diagnostic.Create(
                Rule,
                choosers[1].ApplicationSyntaxReference?.GetSyntax(context.CancellationToken).GetLocation() ?? target.Locations[0],
                target.Name,
                $"[{ShowName(choosers[0])}] and [{ShowName(choosers[1])}] both choose its values"));
        }
    }

    private static string ShowName(AttributeData attribute)
    {
        return attribute.AttributeClass!.Name.Replace("Attribute", "");
    }

    private static string? FindProblem(Compilation compilation, IMethodSymbol property, ITypeSymbol type, AttributeData attribute)
    {
        return type.TypeKind is TypeKind.Error or TypeKind.TypeParameter || attribute.AttributeClass is not { } attributeClass
                || attributeClass.ContainingNamespace?.ToDisplayString() != "Conjecture" ? null
            : attributeClass.MetadataName == "FromAttribute`1" && attributeClass.TypeArguments[0] is INamedTypeSymbol { TypeKind: not TypeKind.Error } provider
                ? FindProviderProblem(compilation, type, provider)
            : attributeClass.MetadataName == "FromMethodAttribute" && attribute.ConstructorArguments.Length == 1 && attribute.ConstructorArguments[0].Value is string name
                ? FindMethodProblem(compilation, type, property.ContainingType, name)
            : null;
    }

    private static string? FindProviderProblem(Compilation compilation, ITypeSymbol type, INamedTypeSymbol provider)
    {
        var given = provider.AllInterfaces
            .Where(static i => i is { MetadataName: "IStrategyProvider`1", TypeArguments.Length: 1 } && i.ContainingNamespace.ToDisplayString() == "Conjecture")
            .Select(static i => i.TypeArguments[0])
            .ToList();
        return given.Count == 0 ? $"'{provider.Name}' doesn't implement IStrategyProvider<T>"
            : given.Any(t => t.TypeKind == TypeKind.Error || IsSame(compilation, t, type)) ? null
            : $"'{provider.Name}' gives {Show(given[0])} and not {Show(type)}";
    }

    private static string? FindMethodProblem(Compilation compilation, ITypeSymbol type, INamedTypeSymbol testClass, string name)
    {
        var methods = testClass.GetMembers(name).OfType<IMethodSymbol>().ToList();
        if (methods.Count != 1)
        {
            return methods.Count == 0 ? $"'{testClass.Name}' has no method '{name}'" : $"'{testClass.Name}' has several methods '{name}'";
        }

        var method = methods[0];
        return !method.IsStatic ? $"'{name}' isn't static"
            : method.Parameters.Length > 0 || method.IsGenericMethod ? $"'{name}' has parameters"
            : method.ReturnType.TypeKind != TypeKind.Error && !IsStrategyOf(compilation, method.ReturnType, type)
                ? $"'{name}' returns {Show(method.ReturnType)} and not Strategy<{Show(type)}>"
            : null;
    }

    private static bool IsStrategyOf(Compilation compilation, ITypeSymbol returned, ITypeSymbol type)
    {
        for (var current = returned; current is not null; current = current.BaseType)
        {
            if (current is INamedTypeSymbol { MetadataName: "Strategy`1" } strategy && strategy.ContainingNamespace.ToDisplayString() == "Conjecture")
            {
                return strategy.TypeArguments[0].TypeKind == TypeKind.Error || IsSame(compilation, strategy.TypeArguments[0], type);
            }
        }

        return false;
    }

    // The names in a tuple make no difference.
    private static bool IsSame(Compilation compilation, ITypeSymbol first, ITypeSymbol second)
    {
        return compilation.ClassifyConversion(first, second).IsIdentity;
    }

    private static string Show(ITypeSymbol type)
    {
        return type.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat);
    }
}