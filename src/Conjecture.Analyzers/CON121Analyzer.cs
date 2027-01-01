// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Collections.Immutable;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace Conjecture.Analyzers;

/// <summary>
/// Reports a method that passes its <c>IGenerationContext</c> on to itself. It works, but Conjecture sees one value, and can't
/// shrink it to one of its parts.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
internal sealed class CON121Analyzer : DiagnosticAnalyzer
{
    internal static readonly DiagnosticDescriptor Rule = new(
        id: "CON121",
        title: "Inner value without a strategy of its own",
        messageFormat: "{0} passes its IGenerationContext on to itself, so a failure can't shrink to a part of the value; use {1}.Generate(inner => {0}(inner, …))",
        category: "Conjecture",
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        description: "Conjecture can replace a value with one inside it only if each is made by a strategy of its own. Make each inner value with Generate and a body, best from one method for all of them.");

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics =>
        ImmutableArray.Create(Rule);

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterOperationAction(AnalyzeInvocation, OperationKind.Invocation);
    }

    private static void AnalyzeInvocation(OperationAnalysisContext context)
    {
        var invocation = (IInvocationOperation)context.Operation;
        var method = invocation.TargetMethod.OriginalDefinition;
        if (CanBeComposed(method)
            && !ChangesWhatItGets(method)
            && PassesOwnContext(invocation, method) is { } parameter
            && IsDirectlyIn(invocation, method, context.ContainingSymbol))
        {
            context.ReportDiagnostic(Diagnostic.Create(Rule, invocation.Syntax.GetLocation(), method.Name, parameter.Name));
        }
    }

    /// <summary>Whether the body of a <c>Strategy.Compose</c> could call the method and return its value.</summary>
    private static bool CanBeComposed(IMethodSymbol method)
    {
        return !method.ReturnsVoid
            && !method.IsAsync
            && method.RefKind == RefKind.None
            && !method.ReturnType.IsRefLikeType
            && method.ReturnType.Name is not ("Task" or "ValueTask" or "IEnumerable" or "IEnumerator" or "IAsyncEnumerable" or "Strategy")
            && method.Parameters.All(static p => p.RefKind == RefKind.None && !p.Type.IsRefLikeType);
    }

    /// <summary>
    /// Whether the method takes a value of the type that it returns. It then walks or changes that value instead of making one.
    /// Built-in types don't count: an <c>int</c> parameter of a method that returns one is more likely a depth.
    /// </summary>
    private static bool ChangesWhatItGets(IMethodSymbol method)
    {
        return method.ReturnType.SpecialType == SpecialType.None
            && method.Parameters.Any(p => SymbolEqualityComparer.Default.Equals(p.Type, method.ReturnType));
    }

    /// <summary>The context parameter of the method that the call passes on unchanged, if any.</summary>
    private static IParameterSymbol? PassesOwnContext(IInvocationOperation invocation, IMethodSymbol method)
    {
        return invocation.Arguments
            .Where(static argument => argument.Value is IParameterReferenceOperation
            {
                Parameter.Type: { Name: "IGenerationContext" } type
            } && type.ContainingNamespace.ToDisplayString() == "Conjecture")
            .Select(static argument => (argument.Parameter, Value: ((IParameterReferenceOperation)argument.Value).Parameter))
            .Where(pair => SymbolEqualityComparer.Default.Equals(pair.Parameter?.OriginalDefinition, pair.Value.OriginalDefinition)
                && SymbolEqualityComparer.Default.Equals(pair.Value.ContainingSymbol.OriginalDefinition, method))
            .Select(static pair => pair.Value)
            .FirstOrDefault();
    }

    /// <summary>
    /// Whether the call is in the method itself, with no body of a strategy in between. In such a body, the inner value already
    /// has a strategy of its own.
    /// </summary>
    private static bool IsDirectlyIn(IOperation operation, IMethodSymbol method, ISymbol containing)
    {
        for (var current = operation.Parent; current is not null; current = current.Parent)
        {
            switch (current)
            {
                case ILocalFunctionOperation local when SymbolEqualityComparer.Default.Equals(local.Symbol.OriginalDefinition, method):
                    return true;
                case IAnonymousFunctionOperation lambda when IsBodyOfStrategy(lambda):
                    return false;
            }
        }

        return SymbolEqualityComparer.Default.Equals(containing.OriginalDefinition, method);
    }

    private static bool IsBodyOfStrategy(IOperation lambda)
    {
        var target = lambda.Parent;
        while (target is IDelegateCreationOperation or IConversionOperation or IParenthesizedOperation)
        {
            target = target.Parent;
        }

        return target is IArgumentOperation { Parent: IInvocationOperation { TargetMethod: { Name: "Compose" or "Generate" } call } }
            && call.ContainingType.Name is "Strategy" or "IGenerationContext"
            && call.ContainingNamespace.ToDisplayString() == "Conjecture";
    }
}