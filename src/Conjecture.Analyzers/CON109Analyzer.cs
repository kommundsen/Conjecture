// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System;
using System.Collections.Immutable;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

using Conjecture.Generators;

namespace Conjecture.Analyzers;

[DiagnosticAnalyzer(LanguageNames.CSharp)]
internal sealed class CON109Analyzer : DiagnosticAnalyzer
{
    internal static readonly DiagnosticDescriptor Rule = new(
        id: "CON109",
        title: "No strategy found for [PropertyTest] parameter",
        messageFormat: "No strategy found for parameter '{0}' of type '{1}'; add [GenerateStrategy] to the type, or use [From<TProvider>]",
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
            Lazy<ImmutableDictionary<string, string>> providers = new(() => ProviderRegistry.Build(start.Compilation));
            start.RegisterSyntaxNodeAction(node => AnalyzeMethod(node, providers), SyntaxKind.MethodDeclaration);
        });
    }

    private static void AnalyzeMethod(
        SyntaxNodeAnalysisContext context, Lazy<ImmutableDictionary<string, string>> providers)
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

            if (typeSymbol is null or IErrorTypeSymbol or ITypeParameterSymbol
                || BuiltInTypes.IsSupported(typeSymbol, type => SymbolHelpers.HasProvider(type, providers.Value)))
            {
                continue;
            }

            var paramName = parameter.Identifier.Text;
            var typeName = typeSyntax.ToString();
            context.ReportDiagnostic(
                Diagnostic.Create(Rule, parameter.Identifier.GetLocation(), paramName, typeName));
        }
    }
}