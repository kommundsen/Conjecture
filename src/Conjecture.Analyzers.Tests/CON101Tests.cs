// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Testing;
using Microsoft.CodeAnalysis.Testing;

namespace Conjecture.Analyzers.Tests;

public sealed class CON101Tests
{
    // --- Equality on unbounded integer strategy ---

    [Fact]
    public async Task Integers_EqualityPredicate_EmitsCon101()
    {
        await VerifyAsync("""
            using Conjecture;
            class Test { void M() { var s = {|CON101:Strategy.Integers<int>().Where(x => x == 42)|}; } }
            """);
    }

    [Fact]
    public async Task Integers_EqualityPredicate_Con101IsWarning()
    {
        await VerifyAsync(
            """
            using Conjecture;
            class Test { void M() { var s = {|#0:Strategy.Integers<int>().Where(x => x == 42)|}; } }
            """,
            new DiagnosticResult("CON101", DiagnosticSeverity.Warning).WithLocation(0));
    }

    [Theory]
    [InlineData("x % 3 == 0")]
    [InlineData("0 == x % 1_000")]
    [InlineData("(x & 7) == 0")]
    public async Task Integers_FewValuesAreEqual_EmitsCon101(string predicate)
    {
        await VerifyAsync($$"""
            using Conjecture;
            class Test { void M() { var s = {|CON101:Strategy.Integers<int>().Where(x => {{predicate}})|}; } }
            """);
    }

    // --- Predicates that keep about half of the values: no diagnostic ---

    [Theory]
    [InlineData("x % 2 == 0")]
    [InlineData("(x % 2) == 1")]
    [InlineData("0 == x % 2")]
    [InlineData("x % 2L == 0")]
    [InlineData("(x & 1) == 0")]
    [InlineData("(x > 5) == true")]
    public async Task Integers_HalfOfTheValuesAreEqual_NoCon101(string predicate)
    {
        await VerifyAsync($$"""
            using Conjecture;
            class Test { void M() { var s = Strategy.Integers<int>().Where(x => {{predicate}}); } }
            """);
    }

    // --- False literal predicate ---

    [Fact]
    public async Task Where_FalseLiteralPredicate_EmitsCon101()
    {
        await VerifyAsync("""
            using Conjecture;
            class Test { void M() { var s = {|CON101:Strategy.Integers<int>().Where(x => false)|}; } }
            """);
    }

    // --- Complex predicates: no diagnostic ---

    [Fact]
    public async Task Where_ComplexPredicate_NoCon101()
    {
        await VerifyAsync("""
            using Conjecture;
            class Test { void M() { var s = Strategy.Integers<int>().Where(x => x > 0 && x < 100); } }
            """);
    }

    // --- Helpers ---

    private static Task VerifyAsync(string source, params DiagnosticResult[] expected)
    {
        CSharpAnalyzerTest<CON101Analyzer, DefaultVerifier> test = new()
        {
            TestCode = source,
            ReferenceAssemblies = TestHelpers.EmptyNet10,
        };
        TestHelpers.AddRuntimeReferences(test.TestState.AdditionalReferences);
        test.ExpectedDiagnostics.AddRange(expected);
        return test.RunAsync();
    }
}