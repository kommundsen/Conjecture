// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Collections.Immutable;
using System.Linq;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Conjecture.Analyzers;

/// <summary>Reports a property that MSTest refuses. MSTest then stops, without running any other test of the project.</summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
internal sealed class CON114Analyzer : DiagnosticAnalyzer
{
    internal static readonly DiagnosticDescriptor Rule = new(
        id: "CON114",
        title: "MSTest can't run this property",
        messageFormat: "MSTest runs no test in this project, because the property '{0}' {1}",
        category: "Conjecture",
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        description: "With MSTest, a property must be public, not static, and return void, Task or ValueTask. Use an assertion instead of returning a bool.");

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
        if (FindProblem(method) is { } problem && method.GetAttributes().Any(static attribute => IsMSTestProperty(attribute.AttributeClass)))
        {
            context.ReportDiagnostic(Diagnostic.Create(Rule, method.Locations[0], method.Name, problem));
        }
    }

    private static string? FindProblem(IMethodSymbol method)
    {
        return method.DeclaredAccessibility != Accessibility.Public ? "isn't public"
            : method.IsStatic ? "is static"
            : method.ReturnsVoid ? (method.IsAsync ? "is async void; return Task instead" : null)
            : IsTask(method.ReturnType) ? null
            : $"returns {method.ReturnType.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat)}; use an assertion instead";
    }

    private static bool IsTask(ITypeSymbol type)
    {
        return type is INamedTypeSymbol { IsGenericType: false, Name: "Task" or "ValueTask" }
            && type.ContainingNamespace.ToDisplayString() == "System.Threading.Tasks";
    }

    private static bool IsMSTestProperty(INamedTypeSymbol? attribute)
    {
        return attribute is { Name: "PropertyTestAttribute", BaseType.Name: "TestMethodAttribute" }
            && attribute.ContainingNamespace.ToDisplayString() == "Conjecture";
    }
}
