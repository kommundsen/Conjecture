// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Testing;
using Microsoft.CodeAnalysis.Testing;

namespace Conjecture.Analyzers.Tests;

public sealed class CON118Tests
{
    private const string Members = """
        private static readonly Strategy<int> Ints = Strategy.Integers<int>(0, 9);
        private readonly Strategy<int> field = Strategy.Integers<int>(0, 9);
        private static void Check(object value) { }
        """;

    [Theory]
    [InlineData("[PropertyTest] void M() { var x = {|CON118:Ints.Sample()|}; }")]
    [InlineData("[PropertyTest] void M() { var x = {|CON118:Ints.Sample(3)|}; }")]
    [InlineData("[PropertyTest] void M() { foreach (var x in {|CON118:Ints.Stream(3)|}) { } }")]
    [InlineData("[PropertyTest] void M() { foreach (var x in {|CON118:Ints.Stream()|}) { } }")]
    [InlineData("[PropertyTest] bool M(int y) => {|CON118:Ints.Sample()|} > y;")]
    [InlineData("[PropertyTest] async Task M() { await Task.Yield(); _ = {|CON118:Ints.Sample()|}; }")]
    [InlineData("[PropertyTest] void M() { int Next() => {|CON118:Ints.Sample()|}; Next(); }")]
    [InlineData("[PropertyTest] void M() { System.Func<int> next = () => {|CON118:Ints.Sample()|}; next(); }")]
    [InlineData("[PropertyTest] void M() { _ = {|CON118:StrategySamplingExtensions.Sample(Ints)|}; }")]
    public async Task InPropertyTest_EmitsCon118(string method)
    {
        await VerifyAsync(method);
    }

    [Theory]
    [InlineData("Task M() => Property.ForAll(Ints, x => x < {|CON118:Ints.Sample()|});")]
    [InlineData("Task M() => Property.ForAll(Ints, x => { var y = {|CON118:Ints.Sample()|}; });")]
    [InlineData("Task M() => Property.ForAll(Ints, async x => { await Task.Yield(); return x < {|CON118:Ints.Sample()|}; });")]
    [InlineData("Task M() => Property.ForAll(Ints, x => { System.Func<int> next = () => {|CON118:Ints.Sample()|}; return next() > x; });")]
    [InlineData("Task M() => Property.ForAll(Ints, async ValueTask (x) => { await Task.Yield(); _ = {|CON118:Ints.Sample()|}; });")]
    [InlineData("Task M() => Property.ForAllParallel(() => {|CON118:Ints.Sample()|}, Ints, (system, x) => x);")]
    [InlineData("Task M() => Property.ForAllParallel(() => 1, Ints, (system, x) => {|CON118:Ints.Sample()|});")]
    [InlineData("Task M() => Property.ForAllEqual(Ints, x => x, x => {|CON118:Ints.Sample()|});")]
    [InlineData("Task M() => Property.FindCounterexample(Ints, x => x < {|CON118:Ints.Sample()|});")]
    [InlineData("Task M() => Property.ForAllFaults(faults => { _ = {|CON118:Ints.Sample()|}; });")]
    public async Task InForAll_EmitsCon118(string method)
    {
        await VerifyAsync(method);
    }

    [Theory]
    [InlineData("Strategy<int> M() => Strategy.Compose(ctx => ctx.Generate(Ints) + {|CON118:Ints.Sample()|});")]
    [InlineData("Strategy<int> M() => Ints.Select(x => x + {|CON118:Ints.Sample()|});")]
    [InlineData("Strategy<int> M() => from x in Ints select x + {|CON118:Ints.Sample()|};")]
    public async Task InStrategy_EmitsCon118(string method)
    {
        await VerifyAsync(method);
    }

    [Theory]
    [InlineData("void M() { _ = Ints.Sample(); }")]
    [InlineData("void M() { _ = Ints.Stream(3); }")]
    [InlineData("void M() { System.Func<int> next = () => Ints.Sample(); }")]
    [InlineData("Task M() => Property.ForAll(Strategy.Integers<int>(0, Ints.Sample()), x => x < 10);")]
    [InlineData("[PropertyTest] void M() { _ = Ints.WithSeed(1).Sample(); }")]
    [InlineData("[PropertyTest] void M() { _ = Ints.WithSeed(1).Stream(3); }")]
    [InlineData("[PropertyTest] void M() { Sample(); } static void Sample() { }")]
    public async Task OutsidePropertyOrWithSeed_NoDiagnostic(string method)
    {
        await VerifyAsync(method);
    }

    [Theory]
    [InlineData("[PropertyTest] void M() { _ = {|#0:Ints.Sample()|}; }", "Sample", "use a parameter with [FromMethod] instead")]
    [InlineData("Task M() => Property.ForAll(Ints, x => x < {|#0:Ints.Sample()|});", "Sample", "make the values part of the strategy that you pass to Property.ForAll")]
    [InlineData("[PropertyTest] Task M() => Property.ForAll(Ints, x => x < {|#0:Ints.Sample()|});", "Sample", "make the values part of the strategy that you pass to Property.ForAll")]
    [InlineData("Strategy<object> M() => Ints.Select(x => (object){|#0:Ints.Stream(x)|});", "Stream", "build the strategy with Strategy.Compose, and take the value with Generate")]
    public async Task Message_SaysWhatToDoInstead(string method, string call, string advice)
    {
        await VerifyAsync(method, new DiagnosticResult(CON118Analyzer.Rule).WithLocation(0).WithArguments(call, advice));
    }

    [Fact]
    public async Task InStateMachine_EmitsCon118()
    {
        var source = Source("""
            sealed class Machine : IStateMachine<int, int>
            {
                public int InitialState() => {|#0:Ints.Sample()|};
                public System.Collections.Generic.IEnumerable<Strategy<int>> Commands(int state) { yield return Strategy.Integers<int>(0, {|#1:Ints.Sample()|}); }
                public int RunCommand(int state, int command) => state + {|#2:Ints.Sample()|};
                public void Invariant(int state) { }
                public static int Unrelated() => Ints.Sample();
            }
            """);

        await VerifyAsync(source, LanguageVersion.Default, [.. Enumerable.Range(0, 3).Select(location =>
            new DiagnosticResult(CON118Analyzer.Rule).WithLocation(location).WithArguments("Sample", "make the value part of a command instead"))]);
    }

    [Theory]
    [InlineData("[PropertyTest] void M() { _ = {|CON118:Ints.Sample()|}; }")]
    [InlineData("[PropertyTest] void M() { _ = Ints.WithSeed(1).Sample(); }")]
    public async Task OlderLanguageVersion_WorksTheSame(string method)
    {
        await VerifyAsync(Source(method), LanguageVersion.CSharp13);
    }

    [Fact]
    public async Task CodeFix_FirstStatement_BecomesParameter()
    {
        await VerifyFixAsync(
            """
                [PropertyTest]
                public void M()
                {
                    var age = {|CON118:Strategy.Integers<int>(0, 120).Sample()|};

                    Check(age);
                }
            """,
            """
                [PropertyTest]
                public void M([FromMethod(nameof(AgeValues))] int age)
                {
                    Check(age);
                }

                private static Strategy<int> AgeValues()
                {
                    return Strategy.Integers<int>(0, 120);
                }
            """);
    }

    [Fact]
    public async Task CodeFix_LaterStatementWithComment_KeepsTheRest()
    {
        await VerifyFixAsync(
            """
                [PropertyTest]
                public void M(int x, int y = 1)
                {
                    var sum = x + y;
                    // The limit
                    int limit = {|CON118:Ints.Select(value => value + 1).Sample()|};
                    Check(sum < limit);
                }

                public void Other() { }
            """,
            """
                [PropertyTest]
                public void M(int x, [FromMethod(nameof(LimitValues))] int limit, int y = 1)
                {
                    var sum = x + y;
                    // The limit
                    Check(sum < limit);
                }

                private static Strategy<int> LimitValues()
                {
                    return Ints.Select(value => value + 1);
                }

                public void Other() { }
            """);
    }

    [Theory]
    [InlineData("[PropertyTest] void M(int max) { var x = {|CON118:Strategy.Integers<int>(0, max).Sample()|}; }")]
    [InlineData("[PropertyTest] void M() { var max = 3; var x = {|CON118:Strategy.Integers<int>(0, max).Sample()|}; }")]
    [InlineData("[PropertyTest] void M() { var x = {|CON118:field.Sample()|}; }")]
    [InlineData("[PropertyTest] void M() { var x = {|CON118:this.field.Sample()|}; }")]
    [InlineData("[PropertyTest] void M() { long x = {|CON118:Ints.Sample()|}; }")]
    [InlineData("[PropertyTest] void M() { var x = {|CON118:Ints.Sample()|} + 1; }")]
    [InlineData("[PropertyTest] void M() { var x = {|CON118:Ints.Sample(3)|}; }")]
    [InlineData("[PropertyTest] void M() { if (true) { var x = {|CON118:Ints.Sample()|}; } }")]
    [InlineData("[PropertyTest] [Example(1)] void M(int y) { var x = {|CON118:Ints.Sample()|}; }")]
    [InlineData("[PropertyTest] [ExamplesFromMethod(nameof(Ages))] void M(int y) { var x = {|CON118:Ints.Sample()|}; } static int[] Ages() => [1];")]
    [InlineData("[PropertyTest] void M() { var x = {|CON118:Ints.Sample()|}; } void XValues() { }")]
    public async Task CodeFix_WhenValueCantMove_IsNotOffered(string method)
    {
        // No fix is offered, so the code and its diagnostic stay as they are.
        await VerifyFixAsync(method, method);
    }

    [Fact]
    public void Con118_IsWarning()
    {
        Assert.Equal(DiagnosticSeverity.Warning, CON118Analyzer.Rule.DefaultSeverity);
    }

    private static string Source(string members)
    {
        return $$"""
            using System.Threading.Tasks;
            using Conjecture;
            sealed class PropertyTestAttribute : System.Attribute { }
            class Tests
            {
            {{Members}}

            {{members}}
            }
            """;
    }

    private static Task VerifyAsync(string method, params DiagnosticResult[] expected)
    {
        return VerifyAsync(Source(method), LanguageVersion.Default, expected);
    }

    private static Task VerifyAsync(string source, LanguageVersion version, params DiagnosticResult[] expected)
    {
        CSharpAnalyzerTest<CON118Analyzer, DefaultVerifier> test = new()
        {
            TestCode = source,
            ReferenceAssemblies = TestHelpers.EmptyNet10,
        };
        test.SolutionTransforms.Add((solution, id) => solution.WithProjectParseOptions(id, new CSharpParseOptions(version)));
        test.ExpectedDiagnostics.AddRange(expected);
        TestHelpers.AddRuntimeReferences(test.TestState.AdditionalReferences);
        return test.RunAsync();
    }

    private static Task VerifyFixAsync(string members, string fixedMembers)
    {
        CSharpCodeFixTest<CON118Analyzer, CON118CodeFix, DefaultVerifier> test = new()
        {
            TestCode = Source(members),
            FixedCode = Source(fixedMembers),
            ReferenceAssemblies = TestHelpers.EmptyNet10,
        };
        TestHelpers.AddRuntimeReferences(test.TestState.AdditionalReferences);
        TestHelpers.AddRuntimeReferences(test.FixedState.AdditionalReferences);
        test.FixedState.MarkupHandling = MarkupMode.Allow;
        return test.RunAsync();
    }
}