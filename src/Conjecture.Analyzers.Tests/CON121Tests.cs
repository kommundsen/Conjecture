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
    [InlineData("static int M(IGenerationContext ctx, int d) { var x = d == 0 ? 0 : {|CON121:M(ctx, d - 1)|}; return x; }")]
    [InlineData("static int M(IGenerationContext ctx) { var x = {|CON121:M(ctx)|}; x++; return x; }")]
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
    // Only draws again, and returns what it gets.
    [InlineData("static int M(IGenerationContext ctx) { var x = ctx.Generate(Strategy.Integers<int>(0, 9)); if (x > 5) { return M(ctx); } return x; }")]
    [InlineData("static int M(IGenerationContext ctx, int max) => ctx.Generate(Strategy.Integers<int>(0, 9)) is var x && x <= max ? x : M(ctx, max);")]
    [InlineData("static int M(IGenerationContext ctx, int max) { var x = ctx.Generate(Strategy.Integers<int>(0, max)); if (x % 2 != 0) { x = M(ctx, max); } return x; }")]
    [InlineData("static int M(IGenerationContext ctx, int max) { var x = ctx.Generate(Strategy.Integers<int>(0, max)); if (x % 2 == 0) { return x; } x = M(ctx, max); return x; }")]
    [InlineData("static int M(IGenerationContext ctx) { var x = M(ctx); return x; }")]
    // The result of the call is not used, so it is not a part of the value.
    [InlineData("static int M(IGenerationContext ctx, System.Collections.Generic.List<int> all, int left) { all.Add(ctx.Generate(Strategy.Integers<int>(0, 9))); if (left > 0) { M(ctx, all, left - 1); } return all.Count; }")]
    [InlineData("static int M(IGenerationContext ctx, System.Collections.Generic.List<int> all, int left) { if (left > 0) { _ = M(ctx, all, left - 1); } return all.Count; }")]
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
        "static int M(IGenerationContext ctx, int depth) => ctx.Generate(inner => depth == 0 ? 0 : M(inner, depth - 1) + 1);")]
    [InlineData(
        "static int M(IGenerationContext ctx, int a) => a == 0 ? ctx.Generate(Strategy.Integers<int>(0, 1)) : {|CON121:M(ctx, a - 1)|} + {|CON121:M(ctx, a / 2)|};",
        "static int M(IGenerationContext ctx, int a) => ctx.Generate(inner => a == 0 ? inner.Generate(Strategy.Integers<int>(0, 1)) : M(inner, a - 1) + M(inner, a / 2));")]
    [InlineData(
        "static int M(IGenerationContext ctx, int inner) => inner == 0 ? 0 : {|CON121:M(ctx: ctx, inner: inner - 1)|};",
        "static int M(IGenerationContext ctx, int inner) => ctx.Generate(inner1 => inner == 0 ? 0 : M(ctx: inner1, inner: inner - 1));")]
    // The branches have different types, so the compiler needs the type.
    [InlineData(
        "static System.IComparable M(IGenerationContext ctx, int d) => d > 0 ? {|CON121:M(ctx, d - 1)|}.ToString() : 1;",
        "static System.IComparable M(IGenerationContext ctx, int d) => ctx.Generate<System.IComparable>(inner => d > 0 ? M(inner, d - 1).ToString() : 1);")]
    public async Task CodeFix_WrapsTheBody(string method, string fixedMethod)
    {
        await VerifyFixAsync(method, fixedMethod);
    }

    [Fact]
    public async Task CodeFix_BlockBody_ReturnsTheWrappedBody()
    {
        await VerifyFixAsync(
            """
                static int M(IGenerationContext ctx, int d)
                {
                    if (d == 0)
                    {
                        return 0;
                    }

                    return {|CON121:M(ctx, d - 1)|};
                }
            """,
            """
                static int M(IGenerationContext ctx, int d)
                {
                    return ctx.Generate(inner =>
                    {
                        if (d == 0)
                        {
                            return 0;
                        }

                        return M(inner, d - 1);
                    });
                }
            """);
    }

    [Fact]
    public async Task CodeFix_ExtensionMethodCalledOnTheContext_WrapsTheBody()
    {
        CSharpCodeFixTest<CON121Analyzer, CON121CodeFix, DefaultVerifier> test = new()
        {
            TestCode = "using Conjecture; static class Makers { static int Make(this IGenerationContext ctx, int d) => d == 0 ? 0 : {|CON121:ctx.Make(d - 1)|} + 1; }",
            FixedCode = "using Conjecture; static class Makers { static int Make(this IGenerationContext ctx, int d) => ctx.Generate(inner => d == 0 ? 0 : inner.Make(d - 1) + 1); }",
            ReferenceAssemblies = TestHelpers.EmptyNet10,
            MarkupOptions = MarkupOptions.UseFirstDescriptor,
        };
        TestHelpers.AddRuntimeReferences(test.TestState.AdditionalReferences);
        TestHelpers.AddRuntimeReferences(test.FixedState.AdditionalReferences);
        test.FixedState.MarkupHandling = MarkupMode.Allow;

        await test.RunAsync();
    }

    [Theory]
    [InlineData("ctx.M(d - 1)")]
    [InlineData("ctx.M(d: d - 1)")]
    public async Task CodeFix_ExtensionBlock_WrapsTheBody(string call)
    {
        var after = call.Replace("ctx.", "inner.", System.StringComparison.Ordinal);
        CSharpCodeFixTest<CON121Analyzer, CON121CodeFix, DefaultVerifier> test = new()
        {
            TestCode = $$"""
                using Conjecture;
                static class Makers { extension(IGenerationContext ctx) { public int M(int d) => d == 0 ? 0 : {|CON121:{{call}}|} + 1; } }
                """,
            FixedCode = $$"""
                using Conjecture;
                static class Makers { extension(IGenerationContext ctx) { public int M(int d) => ctx.Generate(inner => d == 0 ? 0 : {{after}} + 1); } }
                """,
            ReferenceAssemblies = TestHelpers.EmptyNet10,
            MarkupOptions = MarkupOptions.UseFirstDescriptor,
        };
        TestHelpers.AddRuntimeReferences(test.TestState.AdditionalReferences);
        TestHelpers.AddRuntimeReferences(test.FixedState.AdditionalReferences);
        test.FixedState.MarkupHandling = MarkupMode.Allow;

        await test.RunAsync();
    }

    [Fact]
    public async Task CodeFix_InAStruct_IsNotOffered()
    {
        const string code = "struct S { int leaf; int M(IGenerationContext ctx, int d) => d == 0 ? leaf : {|CON121:M(ctx, d - 1)|}; }";

        await VerifyFixAsync(code, code);
    }

    [Theory]
    [InlineData("class Maker(IGenerationContext ctx) { public int Make(int d) => d == 0 ? 0 : {|CON121:Make(d - 1)|} + ctx.Generate(Strategy.Integers<int>(0, 1)); }")]
    [InlineData("class Maker { private readonly IGenerationContext ctx; public Maker(IGenerationContext c) { ctx = c; } public int Make(int d) => d == 0 || ctx.Generate(Strategy.Booleans()) ? 0 : {|CON121:this.Make(d - 1)|}; }")]
    [InlineData("class Maker(IGenerationContext ctx) { private IGenerationContext Context { get; } = ctx; public int Make(int d) => d == 0 || Context.Generate(Strategy.Booleans()) ? 0 : {|CON121:Make(d - 1)|}; }")]
    [InlineData("class Maker(IGenerationContext ctx) { public int Make(int d) => d == 0 ? 0 : {|CON121:new Maker(ctx).Make(d - 1)|} + ctx.Generate(Strategy.Integers<int>(0, 1)); }")]
    // Through other methods: the calls of the method that the others come back to are reported.
    [InlineData("class Maker(IGenerationContext ctx) { public string Make(int d) => d == 0 ? \"\" : ctx.Generate(Strategy.Booleans()) ? Pair(d) : Single(d); private string Pair(int d) => {|CON121:Make(d - 1)|} + {|CON121:Make(d - 1)|}; private string Single(int d) => {|CON121:Make(d - 1)|}; }")]
    [InlineData("class Maker(IGenerationContext ctx) { public string Make(int d) => d == 0 ? Leaf() : Node(d); private string Node(int d) => {|CON121:Make(d - 1)|}; private string Leaf() => ctx.Generate(Strategy.Booleans()).ToString(); }")]
    public async Task ClassKeepsTheContext_EmitsCon121(string type)
    {
        await VerifyAsync(type);
    }

    [Theory]
    // Each inner value is a strategy of its own.
    [InlineData("class Maker(IGenerationContext ctx) { public int Make(int d) => d == 0 || ctx.Generate(Strategy.Booleans()) ? 0 : Part(d - 1); private int Part(int d) => ctx.Generate(inner => new Maker(inner).Make(d)); }")]
    [InlineData("class Maker(IGenerationContext ctx) { public int Make(int d) => d == 0 ? 0 : ctx.Generate(Strategy.Compose(_ => Make(d - 1))); }")]
    // The method that the others come back to makes its value with a body.
    [InlineData("class Maker(IGenerationContext ctx) { public int Make(int d) => ctx.Generate(inner => new Maker(inner).MakeHere(d)); private int MakeHere(int d) => d > 0 && ctx.Generate(Strategy.Booleans()) ? Sum(d) : 1; private int Sum(int d) => Make(d - 1) + Make(d - 1); }")]
    // Only draws again, or does not use the result.
    [InlineData("class Maker(IGenerationContext ctx) { public int Make() => ctx.Generate(Strategy.Integers<int>(0, 9)) is var x && x <= 5 ? x : Make(); }")]
    [InlineData("class Maker(IGenerationContext ctx) { private int count; public int Make(int d) { count += ctx.Generate(Strategy.Integers<int>(0, 9)); if (d > 0) { Make(d - 1); } return count; } }")]
    // No recursion.
    [InlineData("class Maker(IGenerationContext ctx) { public int Make() => Leaf() + Leaf(); private int Leaf() => ctx.Generate(Strategy.Integers<int>(0, 1)); }")]
    // The recursion draws nothing.
    [InlineData("class Maker(IGenerationContext ctx) { public int Make() => Twice(ctx.Generate(Strategy.Integers<int>(0, 9))); private int Twice(int n) => n == 0 ? 0 : 2 + Twice(n - 1); }")]
    // Walks a value that it got.
    [InlineData("class Changer(IGenerationContext ctx) { public System.Version Change(System.Version v) => ctx.Generate(Strategy.Booleans()) ? Inner(v) : v; private System.Version Inner(System.Version v) => Change(v); }")]
    [InlineData("record Term; record Let(Term Body) : Term; class Changer(IGenerationContext ctx) { public Term Change(Term t) => t is Let let && ctx.Generate(Strategy.Booleans()) ? Inside(let) : t; private Term Inside(Let let) => new Let(Change(let.Body)); }")]
    // No value that a Compose could make.
    [InlineData("class Maker(IGenerationContext ctx) { public void Make(int d) { if (d > 0 && ctx.Generate(Strategy.Booleans())) { Make(d - 1); } } }")]
    // No class that keeps the context.
    [InlineData("class Node { public int Size(int d) => d == 0 ? 0 : Size(d - 1); }")]
    public async Task ClassWithOtherCode_NoDiagnostic(string type)
    {
        await VerifyAsync(type);
    }

    [Fact]
    public async Task ClassKeepsTheContext_MessageSaysWhatToWrite()
    {
        await VerifyAsync(
            "class Maker(IGenerationContext context) { public int Make(int d) => d == 0 || context.Generate(Strategy.Booleans()) ? 0 : {|#0:Make(d - 1)|}; }",
            new DiagnosticResult(CON121Analyzer.KeptContextRule).WithLocation(0).WithArguments("Make", "Maker", "context"));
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
        test.MarkupOptions = MarkupOptions.UseFirstDescriptor;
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
        test.MarkupOptions = MarkupOptions.UseFirstDescriptor;
        return test.RunAsync();
    }
}