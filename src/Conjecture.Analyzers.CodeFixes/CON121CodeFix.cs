// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Collections.Immutable;
using System.Composition;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Conjecture.Analyzers;

/// <summary>Turns <c>M(ctx, x)</c> into <c>ctx.Generate(inner =&gt; M(inner, x))</c>.</summary>
[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(CON121CodeFix))]
[Shared]
internal sealed class CON121CodeFix : CodeFixProvider
{
    public override ImmutableArray<string> FixableDiagnosticIds =>
        ImmutableArray.Create(CON121Analyzer.Rule.Id);

    public override FixAllProvider GetFixAllProvider()
    {
        return WellKnownFixAllProviders.BatchFixer;
    }

    public override async Task RegisterCodeFixesAsync(CodeFixContext context)
    {
        var root = await context.Document.GetSyntaxRootAsync(context.CancellationToken).ConfigureAwait(false);
        var model = await context.Document.GetSemanticModelAsync(context.CancellationToken).ConfigureAwait(false);
        if (root is null || model is null
            || root.FindNode(context.Span, getInnermostNodeForTie: true) is not InvocationExpressionSyntax call)
        {
            return;
        }

        var arguments = call.ArgumentList.Arguments;
        var passed = arguments.FirstOrDefault(argument => argument.Expression is IdentifierNameSyntax
            && model.GetSymbolInfo(argument.Expression, context.CancellationToken).Symbol is IParameterSymbol { Type.Name: "IGenerationContext" });
        if (passed is null || !CanMoveIntoLambda(call, passed, model))
        {
            return;
        }

        var used = new HashSet<string>(model.LookupSymbols(call.SpanStart).Select(static symbol => symbol.Name));
        var name = "inner";
        for (var i = 1; used.Contains(name); i++)
        {
            name = "inner" + i;
        }

        var contextName = ((IdentifierNameSyntax)passed.Expression).Identifier.Text;
        var moved = call.ReplaceNode(passed.Expression, SyntaxFactory.IdentifierName(name).WithTriviaFrom(passed.Expression));
        var wrapped = SyntaxFactory.ParseExpression($"{contextName}.Generate({name} => {moved.WithoutTrivia().ToFullString()})")
            .WithTriviaFrom(call);
        context.RegisterCodeFix(
            CodeAction.Create(
                title: $"Generate the inner value with {contextName}.Generate",
                createChangedDocument: _ => Task.FromResult(context.Document.WithSyntaxRoot(root.ReplaceNode(call, wrapped))),
                equivalenceKey: "CON121_Generate"),
            context.Diagnostics);
    }

    /// <summary>
    /// A lambda can't use <c>ref</c>, <c>out</c> or <c>in</c> parameters, and the other arguments must not await or draw from the
    /// outer context.
    /// </summary>
    private static bool CanMoveIntoLambda(InvocationExpressionSyntax call, ArgumentSyntax passed, SemanticModel model)
    {
        return call.DescendantNodes()
            .Where(node => node != passed.Expression && node.Parent is not NameColonSyntax)
            .All(node => node is not (AwaitExpressionSyntax or DeclarationExpressionSyntax)
                && (node is not IdentifierNameSyntax name
                    || model.GetSymbolInfo(name).Symbol is not { } symbol
                    || (symbol is not (IParameterSymbol { RefKind: not RefKind.None } or ILocalSymbol { IsRef: true })
                        && !SymbolEqualityComparer.Default.Equals(symbol, model.GetSymbolInfo(passed.Expression).Symbol))));
    }
}