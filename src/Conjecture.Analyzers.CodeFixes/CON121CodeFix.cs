// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Collections.Immutable;
using System.Composition;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Formatting;
using Microsoft.CodeAnalysis.Simplification;

namespace Conjecture.Analyzers;

/// <summary>Turns the body of <c>M(ctx, x)</c> into <c>ctx.Generate(inner =&gt; …)</c>, so that each call of it gets a strategy of its own.</summary>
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
            || root.FindNode(context.Span, getInnermostNodeForTie: true) is not InvocationExpressionSyntax call
            || model.GetSymbolInfo(call, context.CancellationToken).Symbol is not IMethodSymbol target)
        {
            return;
        }

        // For ctx.M(…), where M is an extension method, this is M with the context as its first parameter again.
        // In an extension(IGenerationContext ctx) block, ctx is declared by the block instead.
        var receiver = (target.ReducedFrom is not null || target.ContainingType.IsExtension) && call.Expression is MemberAccessExpressionSyntax access
            ? access.Expression
            : null;
        target = target.ReducedFrom ?? target;

        // A class that keeps the context needs a second method, which is not something to make up a name for.
        var method = call.Ancestors().FirstOrDefault(node => node is MethodDeclarationSyntax or LocalFunctionStatementSyntax
            && SymbolEqualityComparer.Default.Equals(model.GetDeclaredSymbol(node, context.CancellationToken), target.OriginalDefinition));
        if (method is null || model.GetDeclaredSymbol(method, context.CancellationToken) is not IMethodSymbol declared)
        {
            return;
        }

        var parameter = call.ArgumentList.Arguments
            .Select(static argument => argument.Expression)
            .Prepend(receiver)
            .OfType<ExpressionSyntax>()
            .Select(expression => model.GetSymbolInfo(expression, context.CancellationToken).Symbol)
            .OfType<IParameterSymbol>()
            .FirstOrDefault(p => p.Type.Name == "IGenerationContext"
                && (SymbolEqualityComparer.Default.Equals(p.ContainingSymbol, declared)
                    || (declared.ContainingType.IsExtension && SymbolEqualityComparer.Default.Equals(p.ContainingSymbol, declared.ContainingType))));

        // A lambda in a struct can't use its other members.
        if (parameter is null || declared is { IsStatic: false, ContainingType.IsValueType: true })
        {
            return;
        }

        context.RegisterCodeFix(
            CodeAction.Create(
                title: $"Make the value of {declared.Name} with {parameter.Name}.Generate",
                createChangedDocument: _ => Task.FromResult(context.Document.WithSyntaxRoot(root.ReplaceNode(method, Wrap(method, parameter, model)))),
                equivalenceKey: "CON121_Generate"),
            context.Diagnostics);
    }

    private static SyntaxNode Wrap(SyntaxNode method, IParameterSymbol parameter, SemanticModel model)
    {
        var used = new HashSet<string>(model.LookupSymbols(method.SpanStart).Select(static symbol => symbol.Name));
        used.UnionWith(method.DescendantTokens().Where(static token => token.IsKind(SyntaxKind.IdentifierToken)).Select(static token => token.ValueText));
        var name = "inner";
        for (var i = 1; used.Contains(name); i++)
        {
            name = "inner" + i;
        }

        var (returnType, block, arrow) = method switch
        {
            MethodDeclarationSyntax m => (m.ReturnType, m.Body, m.ExpressionBody),
            _ => (((LocalFunctionStatementSyntax)method).ReturnType, ((LocalFunctionStatementSyntax)method).Body, ((LocalFunctionStatementSyntax)method).ExpressionBody),
        };
        var body = block ?? (SyntaxNode)arrow!.Expression;
        var renamed = body.ReplaceNodes(
            body.DescendantNodesAndSelf().OfType<IdentifierNameSyntax>()
                .Where(node => node.Parent is not NameColonSyntax && SymbolEqualityComparer.Default.Equals(model.GetSymbolInfo(node).Symbol, parameter)),
            (node, _) => SyntaxFactory.IdentifierName(name).WithTriviaFrom(node));

        // The type is left out again where the compiler can tell it from the body.
        var generate = SyntaxFactory.InvocationExpression(
            SyntaxFactory.MemberAccessExpression(
                SyntaxKind.SimpleMemberAccessExpression,
                SyntaxFactory.IdentifierName(parameter.Name),
                SyntaxFactory.GenericName(SyntaxFactory.Identifier("Generate"))
                    .AddTypeArgumentListArguments(returnType.WithoutTrivia())
                    .WithAdditionalAnnotations(Simplifier.Annotation)),
            SyntaxFactory.ArgumentList(SyntaxFactory.SingletonSeparatedList(SyntaxFactory.Argument(
                SyntaxFactory.SimpleLambdaExpression(
                    SyntaxFactory.Parameter(SyntaxFactory.Identifier(name)),
                    (CSharpSyntaxNode)renamed.WithoutTrivia())))));

        if (block is null)
        {
            return method.ReplaceNode(body, generate.WithTriviaFrom(body));
        }

        var returning = SyntaxFactory.Block(SyntaxFactory.ReturnStatement(generate)).WithTriviaFrom(block);
        return method.ReplaceNode(block, returning.WithAdditionalAnnotations(Formatter.Annotation));
    }
}