// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Testing;
using Microsoft.CodeAnalysis.Testing;

namespace Conjecture.Analyzers.Tests;

public sealed class CON115Tests
{
    [Theory]
    [InlineData("""[{|#0:FromMethod("Gone")|}] int x""", "'Tests' has no method 'Gone'")]
    [InlineData("[{|#0:FromMethod(nameof(Texts))|}] int x", "'Texts' returns Strategy<string> and not Strategy<int>")]
    [InlineData("[{|#0:FromMethod(nameof(Plain))|}] int x", "'Plain' returns int and not Strategy<int>")]
    [InlineData("[{|#0:FromMethod(nameof(Instance))|}] int x", "'Instance' isn't static")]
    [InlineData("[{|#0:FromMethod(nameof(WithParameter))|}] int x", "'WithParameter' has parameters")]
    [InlineData("[{|#0:From<TextProvider>|}] int x", "'TextProvider' gives string and not int")]
    [InlineData("[{|#0:From<TextProvider>|}] string[] x", "'TextProvider' gives string and not string[]")]
    [InlineData("[{|#0:From<Untyped>|}] int x", "'Untyped' doesn't implement IStrategyProvider<T>")]
    [InlineData("""[StrategyRegex("a+"), {|#0:StrategyStringLength(1, 5)|}] string x""", "[StrategyRegex] and [StrategyStringLength] both choose its values")]
    [InlineData("[FromMethod(nameof(Texts)), {|#0:StrategySize(1, 5)|}] string x", "[FromMethod] and [StrategySize] both choose its values")]
    [InlineData("[From<TextProvider>, {|#0:StrategyStringLength(1, 5)|}] string x", "[From] and [StrategyStringLength] both choose its values")]
    public async Task WrongStrategy_EmitsCon115(string parameter, string problem)
    {
        await VerifyAsync(parameter, new DiagnosticResult(CON115Analyzer.Rule).WithLocation(0).WithArguments("x", problem));
    }

    [Fact]
    public async Task TwoAttributesOnAProperty_EmitCon115()
    {
        await VerifyAsync(
            """int y) { } [StrategyRegex("a+"), {|#0:StrategyStringLength(1, 5)|}] public string? x { get; set; } public void Q(int z""",
            new DiagnosticResult(CON115Analyzer.Rule).WithLocation(0).WithArguments("x", "[StrategyRegex] and [StrategyStringLength] both choose its values"));
    }

    [Theory]
    [InlineData("[StrategyRegex(\"a+\")] string x")]
    [InlineData("[FromMethod(nameof(Texts))] string x")]
    [InlineData("[FromMethod(nameof(Texts))] string? x")]
    [InlineData("[FromMethod(nameof(Pairs))] (int, int) x")]
    [InlineData("[From<TextProvider>] string x")]
    [InlineData("int x")]
    public async Task RightStrategy_NoDiagnostic(string parameter)
    {
        await VerifyAsync(parameter);
    }

    private static Task VerifyAsync(string parameter, params DiagnosticResult[] expected)
    {
        CSharpAnalyzerTest<CON115Analyzer, DefaultVerifier> test = new()
        {
            TestCode = $$"""
                #nullable enable
                using Conjecture;
                public class TextProvider : IStrategyProvider<string> { public Strategy<string> Create() => Strategy.Strings(); }
                public class Untyped : IStrategyProvider { }
                public class Tests
                {
                    public void P({{parameter}}) { }
                    static Strategy<string> Texts() => Strategy.Strings();
                    static Strategy<(int A, int B)> Pairs() => null!;
                    static int Plain() => 1;
                    Strategy<int> Instance() => null!;
                    static Strategy<int> WithParameter(int y) => null!;
                }
                """,
            ReferenceAssemblies = TestHelpers.EmptyNet10,
        };
        test.ExpectedDiagnostics.AddRange(expected);
        TestHelpers.AddRuntimeReferences(test.TestState.AdditionalReferences);
        return test.RunAsync(TestContext.Current.CancellationToken);
    }
}