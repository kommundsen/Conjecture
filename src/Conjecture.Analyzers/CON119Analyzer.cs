// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Collections.Immutable;
using System.Linq;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;

namespace Conjecture.Analyzers;

/// <summary>
/// Reports settings that <c>Property.ForAllSizes</c> ignores, when the call sets them itself. Settings from elsewhere can be
/// meant for other calls.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
internal sealed class CON119Analyzer : DiagnosticAnalyzer
{
    internal static readonly DiagnosticDescriptor Rule = new(
        id: "CON119",
        title: "Setting that ForAllSizes ignores",
        messageFormat: "Property.ForAllSizes ignores {0}; it only uses Seed and UseCodeConstants",
        category: "Conjecture",
        defaultSeverity: DiagnosticSeverity.Warning,
        isEnabledByDefault: true,
        description: "ForAllSizes decides itself how many inputs it tries and for how long. It only uses Seed and UseCodeConstants, so another setting does nothing.");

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
        if (invocation.TargetMethod is not { Name: "ForAllSizes", ContainingType.Name: "Property" } method
            || method.ContainingNamespace?.ToDisplayString() != "Conjecture")
        {
            return;
        }

        var settings = invocation.Arguments.FirstOrDefault(argument => argument.Parameter?.Name == "settings")?.Value;

        // The compiler converts new() without a type.
        while (settings is IConversionOperation conversion)
        {
            settings = conversion.Operand;
        }

        var initializer = settings switch
        {
            IObjectCreationOperation creation => creation.Initializer,
            IWithOperation copy => copy.Initializer,
            _ => null,
        };
        foreach (var assignment in initializer?.Initializers.OfType<ISimpleAssignmentOperation>() ?? [])
        {
            if (assignment.Target is IPropertyReferenceOperation { Property.Name: not ("Seed" or "UseCodeConstants") } ignored)
            {
                context.ReportDiagnostic(Diagnostic.Create(Rule, assignment.Syntax.GetLocation(), ignored.Property.Name));
            }
        }
    }
}
