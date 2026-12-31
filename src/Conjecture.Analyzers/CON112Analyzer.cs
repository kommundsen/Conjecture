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

        if (method.ContainingNamespace?.ToDisplayString() == "Conjecture"
            && NameOf(method) is { } name
            && (invocation.Parent is IExpressionStatementOperation || (method.Name == "Run" && IsNeverUsed(invocation))))
        {
            context.ReportDiagnostic(Diagnostic.Create(Rule, invocation.Syntax.GetLocation(), name));
        }
    }

    /// <summary>
    /// Whether the task goes to a discard or to a variable that nothing reads. For <c>Property.ForAll</c> that can be on purpose, but
    /// a test in <c>Property.ForAllFaults</c> always needs to know how the run ended.
    /// </summary>
    private static bool IsNeverUsed(IOperation task)
    {
        while (task.Parent is IConversionOperation conversion)
        {
            task = conversion;
        }

        return task.Parent switch
        {
            ISimpleAssignmentOperation { Target: IDiscardOperation } => true,
            IVariableInitializerOperation { Parent: IVariableDeclaratorOperation { Symbol: var variable } } => !IsRead(variable, task),
            _ => false,
        };
    }

    private static bool IsRead(ILocalSymbol variable, IOperation operation)
    {
        while (operation.Parent is { } parent)
        {
            operation = parent;
        }

        return operation.Descendants().Any(o => o is ILocalReferenceOperation reference && SymbolEqualityComparer.Default.Equals(reference.Local, variable));
    }

    private static string? NameOf(IMethodSymbol method)
    {
        return method.ContainingType.Name switch
        {
            "Property" when method.Name is "ForAll" or "ForAllEqual" or "ForAllParallel" or "ForAllSizes" or "ForAllFaults" or "ForAllInterfaceRules" or "FindCounterexample" => $"Property.{method.Name}",

            // The overload without a task has nothing to wait for.
            "Faults" when method.Name == "Run" && method.ReturnType.Name == "Task" => "faults.Run",
            _ => null,
        };
    }
}