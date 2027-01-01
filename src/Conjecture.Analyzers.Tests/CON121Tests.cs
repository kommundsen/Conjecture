// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Testing;
using Microsoft.CodeAnalysis.Testing;

namespace Conjecture.Analyzers.Tests;

public sealed class CON121Tests
{
    [Theory]
    [InlineData("static int M(IGenerationContext ctx, int depth) => depth == 0 ? 0 : {|CON121:M(ctx, depth - 1)|} + 1;")]
    [InlineData("static int M(int depth, IGenerationContext ctx) { if (depth == 0) { return 0; } return {|CON121:M(depth - 1, ctx)|}; }")]
    [InlineData("static int M(IGenerationContext ctx, int depth) => depth == 0 ? 0 : {|CON121:M(depth: depth - 1, ctx: ctx)|};")]
    [InlineData("int M(IGenerationContext ctx, int depth) => depth == 0 ? 0 : {|CON121:this.M(ctx, depth - 1)|};")]
    [InlineData("static System.Collections.Generic.List<T> M<T>(IGenerationContext ctx, T value, int depth) => depth == 0 ? new() { value } : {|CON121:M(ctx, value, depth - 1)|};")]
    [InlineData("static int M(IGenerationContext ctx, int depth) { return depth == 0 ? 0 : System.Array.ConvertAll(new[] { 1, 2 }, _ => {|CON121:M(ctx, depth - 1)|}).Length; }")]
    [InlineData("static int Outer() => Strategy.Compose(ctx => { int Local(IGenerationContext c, int d) => d == 0 ? 0 : {|CON121:Local(c, d - 1)|}; return Local(ctx, 3); }).Sample();")]
    public async Task PassesItsContextToItself_EmitsCon121(string method)
    {
        await VerifyAsync(method);
    }

    [Theory]
    // Each inner value is a strategy of its own.
    [InlineData("static int M(IGenerationContext ctx, int depth) => depth == 0 ? 0 : ctx.Generate(inner => M(inner, depth - 1));")]
    [InlineData("static int M(IGenerationContext ctx, int depth) => depth == 0 ? 0 : ctx.Generate(Strategy.Compose(inner => M(inner, depth - 1)));")]
    [InlineData("static int M(IGenerationContext ctx, int depth) => depth == 0 ? 0 : ctx.Generate(Strategy.Compose(_ => M(ctx, depth - 1)));")]
    [InlineData("static int M(IGenerationContext ctx, int depth) => depth == 0 ? 0 : ctx.Generate(_ => M(ctx, depth - 1));")]
    [InlineData("static int M(IGenerationContext ctx, int depth) => depth == 0 ? 0 : Part(ctx, depth - 1); static int Part(IGenerationContext ctx, int depth) => ctx.Generate(inner => M(inner, depth));")]
    // No recursion, or another method.
    [InlineData("static int M(IGenerationContext ctx) => N(ctx); static int N(IGenerationContext ctx) => ctx.Generate(Strategy.Booleans()) ? 1 : 0;")]
    [InlineData("static int M(IGenerationContext ctx) => M(ctx, 1); static int M(IGenerationContext ctx, int depth) => depth;")]
    [InlineData("static Strategy<int> M(int depth) => depth == 0 ? Strategy.Integers<int>(0, 0) : Strategy.Compose(ctx => ctx.Generate(M(depth - 1)));")]
    // Walks a value that it got, or collects into one.
    [InlineData("static System.Version M(IGenerationContext ctx, System.Version version) => ctx.Generate(Strategy.Booleans()) ? M(ctx, version) : version;")]
    [InlineData("static System.Collections.Generic.List<int> M(IGenerationContext ctx, System.Collections.Generic.List<int> all, int left) => left == 0 ? all : M(ctx, all, left - 1);")]
    // No value that a Compose could make.
    [InlineData("static void M(IGenerationContext ctx, int depth) { if (depth > 0) { M(ctx, depth - 1); } }")]
    [InlineData("static async Task<int> M(IGenerationContext ctx, int depth) => depth == 0 ? 0 : await M(ctx, depth - 1);")]
    [InlineData("static System.Collections.Generic.IEnumerable<int> M(IGenerationContext ctx, int depth) { if (depth > 0) { foreach (var x in M(ctx, depth - 1)) { yield return x; } } }")]
    [InlineData("static int M(IGenerationContext ctx, ref int left) => left-- == 0 ? 0 : M(ctx, ref left);")]
    [InlineData("static int M(IGenerationContext ctx, System.ReadOnlySpan<int> rest) => rest.Length == 0 ? 0 : M(ctx, rest.Slice(1));")]
    [InlineData("static Strategy<int> M(IGenerationContext ctx, int depth) => depth == 0 ? Strategy.Integers<int>(0, 0) : M(ctx, depth - 1);")]
    public async Task OtherCode_NoDiagnostic(string method)
    {
        await VerifyAsync(method);
    }

    [Fact]
    public async Task Message_SaysWhatToWrite()
    {
        await VerifyAsync(
            "static int Make(IGenerationContext context, int depth) => depth == 0 ? 0 : {|#0:Make(context, depth - 1)|};",
            new DiagnosticResult(CON121Analyzer.Rule).WithLocation(0).WithArguments("Make", "context"));
    }

    [Theory]
    [InlineData(
        "static int M(IGenerationContext ctx, int depth) => depth == 0 ? 0 : {|CON121:M(ctx, depth - 1)|} + 1;",
        "static int M(IGenerationContext ctx, int depth) => depth == 0 ? 0 : ctx.Generate(inner => M(inner, depth - 1)) + 1;")]
    [InlineData(
        "static int M(int depth, IGenerationContext ctx) => depth == 0 ? 0 : {|CON121:M(ctx: ctx, depth: depth - 1)|};",
        "static int M(int depth, IGenerationContext ctx) => depth == 0 ? 0 : ctx.Generate(inner => M(ctx: inner, depth: depth - 1));")]
    [InlineData(
        "static int M(IGenerationContext ctx, int inner) => inner == 0 ? 0 : {|CON121:M(ctx, inner - 1)|};",
        "static int M(IGenerationContext ctx, int inner) => inner == 0 ? 0 : ctx.Generate(inner1 => M(inner1, inner - 1));")]
    [InlineData(
        "static int M(IGenerationContext ctx, int a) => a == 0 ? 0 : {|CON121:M(ctx, a - 1)|} + {|CON121:M(ctx, a / 2)|};",
        "static int M(IGenerationContext ctx, int a) => a == 0 ? 0 : ctx.Generate(inner => M(inner, a - 1)) + ctx.Generate(inner => M(inner, a / 2));")]
    public async Task CodeFix_WrapsTheCall(string method, string fixedMethod)
    {
        await VerifyFixAsync(method, fixedMethod);
    }

    [Theory]
    [InlineData("static int M(IGenerationContext ctx, int d) => d == 0 ? 0 : {|CON121:M(ctx, ctx.Generate(Strategy.Integers<int>(0, d - 1)))|};")]
    [InlineData("static int M(IGenerationContext ctx, int d, out int x) { x = 0; return d == 0 ? 0 : M2(ctx); } static int M2(IGenerationContext ctx) => 0;")]
    [InlineData("static int M(IGenerationContext ctx, in int d) { var e = d - 1; return d == 0 ? 0 : M(ctx, e); }")]
    public async Task CodeFix_WhenTheCallCantMove_IsNotOffered(string method)
    {
        await VerifyFixAsync(method, method);
    }

    [Fact]
    public void Con121_IsWarning()
    {
        Assert.Equal(DiagnosticSeverity.Warning, CON121Analyzer.Rule.DefaultSeverity);
    }

    private static string Source(string members)
    {
        return $$"""
            using System.Threading.Tasks;
            using Conjecture;
            class Tests
            {
            {{members}}
            }
            """;
    }

    private static Task VerifyAsync(string method, params DiagnosticResult[] expected)
    {
        CSharpAnalyzerTest<CON121Analyzer, DefaultVerifier> test = new()
        {
            TestCode = Source(method),
            ReferenceAssemblies = TestHelpers.EmptyNet10,
        };
        test.ExpectedDiagnostics.AddRange(expected);
        TestHelpers.AddRuntimeReferences(test.TestState.AdditionalReferences);
        return test.RunAsync();
    }

    private static Task VerifyFixAsync(string method, string fixedMethod)
    {
        CSharpCodeFixTest<CON121Analyzer, CON121CodeFix, DefaultVerifier> test = new()
        {
            TestCode = Source(method),
            FixedCode = Source(fixedMethod),
            ReferenceAssemblies = TestHelpers.EmptyNet10,
        };
        TestHelpers.AddRuntimeReferences(test.TestState.AdditionalReferences);
        TestHelpers.AddRuntimeReferences(test.FixedState.AdditionalReferences);
        test.FixedState.MarkupHandling = MarkupMode.Allow;
        return test.RunAsync();
    }
}