// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System;
using System.Collections.Immutable;

using Conjecture.Generators;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Conjecture.Analyzers;

[DiagnosticAnalyzer(LanguageNames.CSharp)]
internal sealed class CON109Analyzer : DiagnosticAnalyzer
{
    internal static readonly DiagnosticDescriptor Rule = new(
        id: "CON109",
        title: "No strategy found for [PropertyTest] parameter",
        messageFormat: "No strategy found for parameter '{0}' of type '{1}', because {2}. To generate it anyway, write an IStrategyProvider<T> with [DefaultStrategy], or use [FromMethod] on the parameter.",
        category: "Conjecture",
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        description: "All [PropertyTest] parameters must have a resolvable strategy.");

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics =>
        ImmutableArray.Create(Rule);

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterCompilationStartAction(static start =>
        {
            PlainTypes types = new(start.Compilation);
            start.RegisterSyntaxNodeAction(node => AnalyzeMethod(node, types), SyntaxKind.MethodDeclaration);
        });
    }

    private static void AnalyzeMethod(SyntaxNodeAnalysisContext context, PlainTypes types)
    {
        var method = (MethodDeclarationSyntax)context.Node;

        if (!PropertyTestHelper.HasPropertyTestAttribute(method, context.SemanticModel))
        {
            return;
        }

        foreach (var parameter in method.ParameterList.Parameters)
        {
            if (PropertyTestHelper.HasFromAttribute(parameter, context.SemanticModel))
            {
                continue;
            }

            var typeSyntax = parameter.Type;
            if (typeSyntax is null)
            {
                continue;
            }

            var typeSymbol = context.SemanticModel.GetTypeInfo(typeSyntax).Type;

            if (typeSymbol is null || !PlainTypes.IsKnown(typeSymbol))
            {
                continue;
            }

            string? problem;

            // It remembers what it found, and methods are analyzed in parallel.
            lock (types)
            {
                problem = types.FindProblem(typeSymbol);
            }

            if (problem is null)
            {
                continue;
            }

            var paramName = parameter.Identifier.Text;
            var typeName = typeSyntax.ToString();
            context.ReportDiagnostic(
                Diagnostic.Create(Rule, parameter.Identifier.GetLocation(), paramName, typeName, problem));
        }
    }
}