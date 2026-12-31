// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Collections.Immutable;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace Conjecture.Analyzers;

/// <summary>
/// Reports <c>Sample()</c> and <c>Stream()</c> in code that Conjecture runs for each example. A strategy with a seed is
/// fine, because it gives the same values each time.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
internal sealed class CON118Analyzer : DiagnosticAnalyzer
{
    internal static readonly DiagnosticDescriptor Rule = new(
        id: "CON118",
        title: "Sample() or Stream() inside a property",
        messageFormat: "{0}() picks random values that Conjecture doesn't know about, so it can't repeat or shrink a failure; {1}",
        category: "Conjecture",
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        description: "Sample() and Stream() pick their own random values. In a property, a seed doesn't repeat them and a failure doesn't get smaller. Let Conjecture generate the values instead.");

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
        if (IsUnseededSampling(invocation.TargetMethod)
            && (AdviceForLambda(invocation) ?? AdviceForMember(context.ContainingSymbol)) is { } advice)
        {
            context.ReportDiagnostic(Diagnostic.Create(
                Rule, invocation.Syntax.GetLocation(), invocation.TargetMethod.Name, advice));
        }
    }

    private static bool IsUnseededSampling(IMethodSymbol method)
    {
        if (method.Name is not ("Sample" or "Stream") || !IsInConjecture(method))
        {
            return false;
        }

        // Before C# 14, the compiler sees an extension method instead of a member of an extension block.
        var receiver = method.ContainingType.ExtensionParameter ?? method.Parameters.FirstOrDefault();
        return receiver?.Type.Name == "Strategy";
    }

    /// <summary>Looks for the innermost lambda that is passed to Conjecture, which runs it for each example.</summary>
    private static string? AdviceForLambda(IOperation operation)
    {
        for (var current = operation.Parent; current is not null; current = current.Parent)
        {
            if (current is not IAnonymousFunctionOperation)
            {
                continue;
            }

            var target = current.Parent;
            while (target is IDelegateCreationOperation or IConversionOperation or IParenthesizedOperation)
            {
                target = target.Parent;
            }

            if (target is IArgumentOperation { Parent: IInvocationOperation call } && IsInConjecture(call.TargetMethod))
            {
                return call.TargetMethod.Name is "ForAll" or "ForAllEqual" or "ForAllParallel" or "FindCounterexample"
                    ? $"make the values part of the strategy that you pass to Property.{call.TargetMethod.Name}"
                    : call.TargetMethod.Name == "ForAllFaults"
                    ? "take the values from a parameter of the test, or from a Property.ForAll around this"
                    : "build the strategy with Strategy.Compose, and take the value with Generate";
            }
        }

        return null;
    }

    private static string? AdviceForMember(ISymbol member)
    {
        return member is not IMethodSymbol method
            ? null
            : IsPropertyTest(method)
            ? "use a parameter with [FromMethod] instead"
            : IsStateMachineMember(method)
            ? "make the value part of a command instead"
            : null;
    }

    private static bool IsPropertyTest(IMethodSymbol method)
    {
        return method.GetAttributes().Any(attribute =>
            attribute.AttributeClass is { } type
            && (type.Name == "PropertyTestAttribute" || type.AllInterfaces.Any(face => face.Name == "IPropertyTest" && IsInConjecture(face))));
    }

    private static bool IsStateMachineMember(IMethodSymbol method)
    {
        return method.ContainingType.AllInterfaces
            .Where(type => type.Name is "IStateMachine" or "IStateMachineAsync" && IsInConjecture(type))
            .SelectMany(type => type.GetMembers())
            .Any(member => SymbolEqualityComparer.Default.Equals(
                method.ContainingType.FindImplementationForInterfaceMember(member), method));
    }

    private static bool IsInConjecture(ISymbol symbol)
    {
        return symbol.ContainingNamespace?.ToDisplayString() == "Conjecture";
    }
}