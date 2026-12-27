// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Collections.Immutable;
using System.Composition;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Formatting;

namespace Conjecture.Analyzers;

/// <summary>
/// Turns <c>var x = strategy.Sample();</c> in a [PropertyTest] method into a parameter with [FromMethod]. Other forms get
/// no fix, because the strategy would have to be rebuilt.
/// </summary>
[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(CON118CodeFix))]
[Shared]
internal sealed class CON118CodeFix : CodeFixProvider
{
    public override ImmutableArray<string> FixableDiagnosticIds =>
        ImmutableArray.Create(CON118Analyzer.Rule.Id);

    // Each fix changes the same parameter list, which the batch fixer can't merge.
    public override FixAllProvider? GetFixAllProvider()
    {
        return null;
    }

    public override async Task RegisterCodeFixesAsync(CodeFixContext context)
    {
        var root = await context.Document.GetSyntaxRootAsync(context.CancellationToken).ConfigureAwait(false);
        var model = await context.Document.GetSemanticModelAsync(context.CancellationToken).ConfigureAwait(false);
        if (root is null || model is null)
        {
            return;
        }

        var node = root.FindNode(context.Span, getInnermostNodeForTie: true);
        if (node is not InvocationExpressionSyntax
            {
                ArgumentList.Arguments.Count: 0,
                Expression: MemberAccessExpressionSyntax { Name.Identifier.Text: "Sample", Expression: var strategy },
                Parent: EqualsValueClauseSyntax
                {
                    Parent: VariableDeclaratorSyntax
                    {
                        Parent: VariableDeclarationSyntax
                        {
                            Variables.Count: 1,
                            Parent: LocalDeclarationStatementSyntax
                            {
                                Parent: BlockSyntax { Parent: MethodDeclarationSyntax { Parent: TypeDeclarationSyntax type } method }
                            } statement
                        }
                    } variable
                }
            } sample
            || !statement.UsingKeyword.IsKind(SyntaxKind.None)
            || !PropertyTestHelper.HasPropertyTestAttribute(method, model)
            || HasExamples(method, model)
            || model.GetDeclaredSymbol(variable, context.CancellationToken) is not ILocalSymbol { IsRef: false } local
            || !SymbolEqualityComparer.Default.Equals(local.Type, model.GetTypeInfo(sample, context.CancellationToken).Type)
            || !CanMoveToStaticMethod(strategy, model, context.CancellationToken)
            || model.GetDeclaredSymbol(type, context.CancellationToken) is not { } typeSymbol)
        {
            return;
        }

        var name = variable.Identifier.ValueText;
        var methodName = char.ToUpperInvariant(name[0]) + name.Substring(1) + "Values";
        if (typeSymbol.GetMembers(methodName).Any())
        {
            return;
        }

        var valueType = local.Type.ToMinimalDisplayString(model, method.SpanStart);
        context.RegisterCodeFix(
            CodeAction.Create(
                title: $"Make '{name}' a parameter",
                createChangedDocument: _ => Task.FromResult(
                    context.Document.WithSyntaxRoot(MoveToParameter(root, type, method, statement, variable, strategy, methodName, valueType))),
                equivalenceKey: "CON118_MakeParameter"),
            context.Diagnostics);
    }

    private static SyntaxNode MoveToParameter(
        SyntaxNode root,
        TypeDeclarationSyntax type,
        MethodDeclarationSyntax method,
        LocalDeclarationStatementSyntax statement,
        VariableDeclaratorSyntax variable,
        ExpressionSyntax strategy,
        string methodName,
        string valueType)
    {
        // Parsed as part of a method, because a parameter can't be parsed on its own.
        var parameter = ((MethodDeclarationSyntax)SyntaxFactory.ParseMemberDeclaration(
            $"void M([FromMethod(nameof({methodName}))] {valueType} {variable.Identifier.Text}) {{ }}")!).ParameterList.Parameters[0];

        var parameters = method.ParameterList.Parameters;
        var position = parameters.TakeWhile(existing => existing.Default is null && !existing.Modifiers.Any(SyntaxKind.ParamsKeyword)).Count();

        var keepLeading = HasComment(statement.GetLeadingTrivia());
        var newMethod = method.RemoveNode(
            statement,
            (keepLeading ? SyntaxRemoveOptions.KeepLeadingTrivia : SyntaxRemoveOptions.KeepNoTrivia)
                | (HasComment(statement.GetTrailingTrivia()) ? SyntaxRemoveOptions.KeepTrailingTrivia : SyntaxRemoveOptions.KeepNoTrivia))!;
        newMethod = newMethod.WithParameterList(
            newMethod.ParameterList.WithParameters(newMethod.ParameterList.Parameters.Insert(position, parameter)));
        if (!keepLeading && method.Body!.Statements[0] == statement && newMethod.Body!.Statements.FirstOrDefault() is { } first)
        {
            newMethod = newMethod.ReplaceNode(first, first.WithLeadingTrivia(
                first.GetLeadingTrivia().SkipWhile(trivia => trivia.IsKind(SyntaxKind.EndOfLineTrivia))));
        }

        var newLine = method.DescendantTrivia().FirstOrDefault(trivia => trivia.IsKind(SyntaxKind.EndOfLineTrivia)).ToString();
        newLine = newLine.Length == 0 ? "\n" : newLine;
        var provider = SyntaxFactory.ParseMemberDeclaration(
                $"private static Strategy<{valueType}> {methodName}(){newLine}{{{newLine}return {strategy.WithoutTrivia().ToFullString()};{newLine}}}")!
            .WithLeadingTrivia(SyntaxFactory.EndOfLine(newLine))
            .WithTrailingTrivia(SyntaxFactory.EndOfLine(newLine));

        var index = type.Members.IndexOf(method);
        var newType = type.WithMembers(type.Members
            .Replace(method, newMethod.WithAdditionalAnnotations(Formatter.Annotation))
            .Insert(index + 1, provider.WithAdditionalAnnotations(Formatter.Annotation)));
        return root.ReplaceNode(type, newType);
    }

    private static bool HasComment(SyntaxTriviaList list)
    {
        return list.Any(trivia => !trivia.IsKind(SyntaxKind.WhitespaceTrivia) && !trivia.IsKind(SyntaxKind.EndOfLineTrivia));
    }

    /// <summary>An example lists a value for each parameter, so a new parameter would break it.</summary>
    private static bool HasExamples(MethodDeclarationSyntax method, SemanticModel model)
    {
        return model.GetDeclaredSymbol(method)?.GetAttributes()
            .Any(attribute => attribute.AttributeClass?.Name is "ExampleAttribute" or "ExamplesFromMethodAttribute") == true;
    }

    private static bool CanMoveToStaticMethod(ExpressionSyntax expression, SemanticModel model, CancellationToken cancellationToken)
    {
        foreach (var node in expression.DescendantNodesAndSelf())
        {
            if (node is ThisExpressionSyntax or BaseExpressionSyntax or AwaitExpressionSyntax)
            {
                return false;
            }

            if (node is not SimpleNameSyntax name)
            {
                continue;
            }

            var symbol = model.GetSymbolInfo(name, cancellationToken).Symbol;
            var isLocal = symbol is ILocalSymbol or IParameterSymbol or IRangeVariableSymbol or IMethodSymbol { MethodKind: MethodKind.LocalFunction };
            if (isLocal && !symbol!.DeclaringSyntaxReferences.Any(reference => expression.FullSpan.Contains(reference.Span)))
            {
                return false;
            }

            var hasReceiver = (name.Parent is MemberAccessExpressionSyntax access && access.Name == name)
                || name.Parent is MemberBindingExpressionSyntax or NameEqualsSyntax or NameColonSyntax
                || (name.Parent is AssignmentExpressionSyntax { Parent: InitializerExpressionSyntax } assignment && assignment.Left == name);
            if (!hasReceiver && symbol is { IsStatic: false } and (IFieldSymbol or IPropertySymbol or IEventSymbol or IMethodSymbol { MethodKind: MethodKind.Ordinary }))
            {
                return false;
            }
        }

        return true;
    }
}