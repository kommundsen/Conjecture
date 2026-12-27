// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Collections.Immutable;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Testing;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Operations;
using Microsoft.CodeAnalysis.Testing;

namespace Conjecture.Analyzers.Tests;

public sealed class PropertyCancellationSuppressorTests
{
    [Fact]
    public async Task ForAll_IsSuppressed()
    {
        await VerifyAsync("await {|#0:Property.ForAll(Strategy.Booleans(), x => x)|};", isSuppressed: true);
    }

    [Fact]
    public async Task CallInsideTheProperty_IsNotSuppressed()
    {
        await VerifyAsync("await Property.ForAll(Strategy.Booleans(), x => {|#0:Task.Delay(1)|}, cancellationToken: default);", isSuppressed: false);
    }

    private static Task VerifyAsync(string statement, bool isSuppressed)
    {
        SuppressorTest test = new()
        {
            TestCode = $$"""
                using System.Threading.Tasks;
                using Conjecture;
                class Tests { async Task M() { {{statement}} } }
                """,
            ReferenceAssemblies = TestHelpers.EmptyNet10,
        };
        test.ExpectedDiagnostics.Add(new DiagnosticResult(XunitRule.Rule).WithLocation(0).WithIsSuppressed(isSuppressed));
        TestHelpers.AddRuntimeReferences(test.TestState.AdditionalReferences);
        return test.RunAsync();
    }

    private sealed class SuppressorTest : CSharpAnalyzerTest<PropertyCancellationSuppressor, DefaultVerifier>
    {
        protected override IEnumerable<DiagnosticAnalyzer> GetDiagnosticAnalyzers()
        {
            return [.. base.GetDiagnosticAnalyzers(), new XunitRule()];
        }
    }

    /// <summary>Reports the same calls as xUnit's own rule, for the ones that these tests make.</summary>
#pragma warning disable RS1001, RS2008 // Only for these tests, and not a rule of Conjecture.
    private sealed class XunitRule : DiagnosticAnalyzer
    {
        internal static readonly DiagnosticDescriptor Rule = new(
            "xUnit1051", "Pass a token", "Pass a token", "Usage", DiagnosticSeverity.Warning, isEnabledByDefault: true);

        public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics => [Rule];

        public override void Initialize(AnalysisContext context)
        {
            context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
            context.EnableConcurrentExecution();
            context.RegisterOperationAction(static context =>
            {
                var call = (IInvocationOperation)context.Operation;
                if (call.TargetMethod.Name == "Delay" || call.Arguments.Any(static a => a.ArgumentKind == ArgumentKind.DefaultValue && a.Parameter!.Name == "cancellationToken"))
                {
                    context.ReportDiagnostic(Diagnostic.Create(Rule, call.Syntax.GetLocation()));
                }
            }, OperationKind.Invocation);
        }
    }
}
