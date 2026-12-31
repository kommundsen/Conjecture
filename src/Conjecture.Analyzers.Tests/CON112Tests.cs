// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Testing;
using Microsoft.CodeAnalysis.Testing;

namespace Conjecture.Analyzers.Tests;

public sealed class CON112Tests
{
    [Theory]
    [InlineData("void M() { {|CON112:Property.ForAll(Strategy.Booleans(), x => x)|}; }")]
    [InlineData("void M() => {|CON112:Property.ForAll(Strategy.Booleans(), x => x)|};")]
    [InlineData("void M() { System.Action a = () => {|CON112:Property.ForAll(Strategy.Booleans(), x => x)|}; }")]
    [InlineData("void M() { {|CON112:Property.ForAllParallel(() => 1, Strategy.Booleans(), (x, y) => y)|}; }")]
    [InlineData("void M() { {|CON112:Property.ForAllEqual(Strategy.Booleans(), x => x, x => x)|}; }")]
    [InlineData("void M() { {|CON112:Property.ForAllInterfaceRules(Strategy.Booleans())|}; }")]
    [InlineData("void M() { {|CON112:Property.ForAllSizes(Strategy.Booleans(), x => { })|}; }")]
    [InlineData("void M() { {|CON112:Property.ForAllFaults(faults => { })|}; }")]
    public async Task TaskIsDropped_EmitsCon112(string method)
    {
        await VerifyAsync(method);
    }

    [Theory]
    [InlineData("async Task M() { await Property.ForAll(Strategy.Booleans(), x => x); }")]
    [InlineData("Task M() => Property.ForAll(Strategy.Booleans(), x => x);")]
    [InlineData("Task M() { return Property.ForAll(Strategy.Booleans(), x => x); }")]
    [InlineData("void M() { Property.ForAll(Strategy.Booleans(), x => x).GetAwaiter().GetResult(); }")]
    [InlineData("void M() { _ = Property.ForAll(Strategy.Booleans(), x => x); }")]
    [InlineData("void M() { System.Func<Task> f = () => Property.ForAll(Strategy.Booleans(), x => x); }")]
    public async Task TaskIsUsed_NoDiagnostic(string method)
    {
        await VerifyAsync(method);
    }

    [Fact]
    public async Task RunOfFaultsIsDropped_EmitsCon112()
    {
        await VerifyAsync(
            "Task M() => Property.ForAllFaults(faults => { {|#0:faults.Run(async () => { await Task.Yield(); })|}; });",
            new DiagnosticResult(CON112Analyzer.Rule).WithLocation(0).WithArguments("faults.Run"));
    }

    [Theory]
    [InlineData("_ = {0};")]
    [InlineData("var run = {0};")]
    [InlineData("Task run = {0};")]
    public async Task RunOfFaultsIsNeverUsed_EmitsCon112(string statement)
    {
        await VerifyAsync(
            $"Task M() => Property.ForAllFaults(faults => {{ {statement.Replace("{0}", "{|#0:faults.Run(async () => { await Task.Yield(); })|}")} }});",
            new DiagnosticResult(CON112Analyzer.Rule).WithLocation(0).WithArguments("faults.Run"));
    }

    [Theory]
    [InlineData("Task M() => Property.ForAllFaults(async faults => { var run = faults.Run(async () => { await Task.Yield(); }); await run; });")]
    [InlineData("Task M() => Property.ForAllFaults(faults => { var run = faults.Run(async () => { await Task.Yield(); }); return run; });")]
    [InlineData("Task M() => Property.ForAllFaults(faults => { _ = faults.Run(() => { }); });")]
    [InlineData("Task M() => Property.ForAllFaults(faults => { faults.Run(() => { }); });")]
    [InlineData("Task M() => Property.ForAllFaults(faults => faults.Run(async () => { await Task.Yield(); }));")]
    [InlineData("Task M() => Property.ForAllFaults(async faults => { await faults.Run(async () => { await Task.Yield(); }); });")]
    public async Task RunOfFaultsIsUsed_NoDiagnostic(string method)
    {
        await VerifyAsync(method);
    }

    [Fact]
    public async Task OtherForAll_NoDiagnostic()
    {
        await VerifyAsync("static void ForAll() { } void M() { ForAll(); }");
    }

    [Theory]
    [InlineData("ForAll(Strategy.Booleans(), x => x)", "ForAll")]
    [InlineData("ForAllEqual(Strategy.Booleans(), x => x, x => x)", "ForAllEqual")]
    [InlineData("ForAllParallel(() => 1, Strategy.Booleans(), (x, y) => y)", "ForAllParallel")]
    [InlineData("ForAllSizes(Strategy.Booleans(), x => { })", "ForAllSizes")]
    [InlineData("ForAllFaults(faults => { })", "ForAllFaults")]
    [InlineData("FindCounterexample(Strategy.Booleans(), x => x)", "FindCounterexample")]
    public async Task TaskIsDropped_NamesTheMethod(string call, string name)
    {
        await VerifyAsync($"void M() {{ {{|#0:Property.{call}|}}; }}", new DiagnosticResult(CON112Analyzer.Rule).WithLocation(0).WithArguments($"Property.{name}"));
    }

    [Fact]
    public void Con112_IsError()
    {
        Assert.Equal(DiagnosticSeverity.Error, CON112Analyzer.Rule.DefaultSeverity);
    }

    private static Task VerifyAsync(string method, params DiagnosticResult[] expected)
    {
        CSharpAnalyzerTest<CON112Analyzer, DefaultVerifier> test = new()
        {
            TestCode = $$"""
                using System.Threading.Tasks;
                using Conjecture;
                class Tests { {{method}} }
                """,
            ReferenceAssemblies = TestHelpers.EmptyNet10,
        };
        test.ExpectedDiagnostics.AddRange(expected);
        TestHelpers.AddRuntimeReferences(test.TestState.AdditionalReferences);
        return test.RunAsync();
    }
}