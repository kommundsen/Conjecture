// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Testing;
using Microsoft.CodeAnalysis.Testing;

namespace Conjecture.Analyzers.Tests;

public sealed class CON104Tests
{
    // --- Property.Assume(false) literal → CON104 ---

    [Fact]
    public async Task Assume_FalseLiteral_EmitsCon104()
    {
        await VerifyAsync("""
            using Conjecture;
            class Tests { void M() { {|CON104:Property.Assume(false)|}; } }
            """);
    }

    [Fact]
    public async Task Assume_FalseLiteral_Con104IsWarning()
    {
        await VerifyAsync(
            """
            using Conjecture;
            class Tests { void M() { {|#0:Property.Assume(false)|}; } }
            """,
            new DiagnosticResult("CON104", DiagnosticSeverity.Warning).WithLocation(0));
    }

    // --- Property.Assume(true) → no diagnostic ---

    [Fact]
    public async Task Assume_TrueLiteral_NoCon104()
    {
        await VerifyAsync("""
            using Conjecture;
            class Tests { void M() { Property.Assume(true); } }
            """);
    }

    // --- Property.Assume(variable) → no diagnostic ---

    [Fact]
    public async Task Assume_VariableArgument_NoCon104()
    {
        await VerifyAsync("""
            using Conjecture;
            class Tests { void M(bool condition) { Property.Assume(condition); } }
            """);
    }

    // --- Helpers ---

    private static Task VerifyAsync(string source, params DiagnosticResult[] expected)
    {
        CSharpAnalyzerTest<CON104Analyzer, DefaultVerifier> test = new()
        {
            TestCode = source,
            ReferenceAssemblies = TestHelpers.EmptyNet10,
        };
        TestHelpers.AddRuntimeReferences(test.TestState.AdditionalReferences);
        test.ExpectedDiagnostics.AddRange(expected);
        return test.RunAsync();
    }
}