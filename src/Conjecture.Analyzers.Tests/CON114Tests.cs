// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Testing;
using Microsoft.CodeAnalysis.Testing;

namespace Conjecture.Analyzers.Tests;

public sealed class CON114Tests
{
    [Theory]
    [InlineData("public bool {|#0:P|}(int x) => true;", "returns bool; use an assertion instead")]
    [InlineData("public Task<bool> {|#0:P|}(int x) => null;", "returns Task<bool>; use an assertion instead")]
    [InlineData("public ValueTask<bool> {|#0:P|}(int x) => default;", "returns ValueTask<bool>; use an assertion instead")]
    [InlineData("public async void {|#0:P|}(int x) => await Task.Yield();", "is async void; return Task instead")]
    [InlineData("public static void {|#0:P|}(int x) { }", "is static")]
    [InlineData("void {|#0:P|}(int x) { }", "isn't public")]
    public async Task MSTestRefusesTheProperty_EmitsCon114(string method, string problem)
    {
        await VerifyAsync(method, "TestMethodAttribute", new DiagnosticResult(CON114Analyzer.Rule).WithLocation(0).WithArguments("P", problem));
    }

    [Theory]
    [InlineData("public void P(int x) { }")]
    [InlineData("public Task P(int x) => Task.CompletedTask;")]
    [InlineData("public async ValueTask P(int x) => await Task.Yield();")]
    public async Task MSTestRunsTheProperty_NoDiagnostic(string method)
    {
        await VerifyAsync(method, "TestMethodAttribute");
    }

    [Fact]
    public async Task OtherFramework_NoDiagnostic()
    {
        await VerifyAsync("public bool P(int x) => true;", "FactAttribute");
    }

    [Fact]
    public void Con114_IsError()
    {
        Assert.Equal(DiagnosticSeverity.Error, CON114Analyzer.Rule.DefaultSeverity);
    }

    private static Task VerifyAsync(string method, string baseAttribute, params DiagnosticResult[] expected)
    {
        CSharpAnalyzerTest<CON114Analyzer, DefaultVerifier> test = new()
        {
            TestCode = $$"""
                using System.Threading.Tasks;
                using Conjecture;
                public class {{baseAttribute}} : System.Attribute { }
                namespace Conjecture { public class PropertyTestAttribute : {{baseAttribute}} { } }
                public class Tests { [PropertyTest] {{method}} }
                """,
            ReferenceAssemblies = TestHelpers.EmptyNet10,
        };
        test.ExpectedDiagnostics.AddRange(expected);
        TestHelpers.AddRuntimeReferences(test.TestState.AdditionalReferences);
        return test.RunAsync();
    }
}
