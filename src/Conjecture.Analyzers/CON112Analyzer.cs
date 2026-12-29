// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Collections.Immutable;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace Conjecture.Analyzers;

[DiagnosticAnalyzer(LanguageNames.CSharp)]
internal sealed class CON112Analyzer : DiagnosticAnalyzer
{
    internal static readonly DiagnosticDescriptor Rule = new(
        id: "CON112",
        title: "Property.ForAll is not awaited",
        messageFormat: "Await {0}; without it the test passes even if the property is false",
        category: "Conjecture",
        defaultSeverity: DiagnosticSeverity.Error,
        isEnabledByDefault: true,
        description: "Property.ForAll reports a failure through the task that it returns. When nothing awaits that task, the failure is lost.");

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
        var method = invocation.TargetMethod;

        // A statement drops the task. An assignment, also to a discard, shows that it is on purpose.
        if (invocation.Parent is IExpressionStatementOperation
            && method.ContainingNamespace.ToDisplayString() == "Conjecture"
            && NameOf(method) is { } name)
        {
            context.ReportDiagnostic(Diagnostic.Create(Rule, invocation.Syntax.GetLocation(), name));
        }
    }

    private static string? NameOf(IMethodSymbol method)
    {
        return method.ContainingType.Name switch
        {
            "Property" when method.Name is "ForAll" or "ForAllEqual" or "ForAllParallel" or "ForAllSizes" or "ForAllFaults" or "ForAllInterfaceRules" => $"Property.{method.Name}",

            // The overload without a task has nothing to wait for.
            "Faults" when method.Name == "Run" && method.ReturnType.Name == "Task" => "faults.Run",
            _ => null,
        };
    }
}