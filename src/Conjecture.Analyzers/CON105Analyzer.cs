// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Collections.Immutable;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Conjecture.Analyzers;

[DiagnosticAnalyzer(LanguageNames.CSharp)]
internal sealed class CON105Analyzer : DiagnosticAnalyzer
{
    internal static readonly DiagnosticDescriptor Rule = new(
        id: "CON105",
        title: "[GenerateStrategy] provider exists but [From<T>] not used",
        messageFormat: "Parameter '{0}' of type '{1}' has a [GenerateStrategy] provider; use [From<{1}StrategyProvider>] to opt in",
        category: "Conjecture",
        defaultSeverity: DiagnosticSeverity.Info,
        isEnabledByDefault: true,
        description: "When a type is decorated with [GenerateStrategy], its generated provider should be referenced explicitly via [From<T>] on the parameter.");

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics =>
        ImmutableArray.Create(Rule);

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterSyntaxNodeAction(AnalyzeMethod, SyntaxKind.MethodDeclaration);
    }

    private static void AnalyzeMethod(SyntaxNodeAnalysisContext context)
    {
        var method = (MethodDeclarationSyntax)context.Node;

        if (!PropertyTestHelper.HasPropertyTestAttribute(method, context.SemanticModel))
        {
            return;
        }

        foreach (var param in method.ParameterList.Parameters)
        {
            if (param.Type is null)
            {
                continue;
            }

            if (context.SemanticModel.GetSymbolInfo(param.Type).Symbol is not INamedTypeSymbol typeSymbol)
            {
                continue;
            }

            if (!PropertyTestHelper.HasGenerateStrategyAttribute(typeSymbol))
            {
                continue;
            }

            if (PropertyTestHelper.HasFromAttribute(param, context.SemanticModel))
            {
                continue;
            }

            context.ReportDiagnostic(Diagnostic.Create(
                Rule,
                param.GetLocation(),
                param.Identifier.Text,
                typeSymbol.Name));
        }
    }
}