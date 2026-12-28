// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using Microsoft.CodeAnalysis.CSharp.Testing;
using Microsoft.CodeAnalysis.Testing;

namespace Conjecture.Analyzers.Tests;

public sealed class CON119Tests
{
    [Theory]
    [InlineData("Property.ForAllSizes(Ints, _ => { }, settings: new() { {|CON119:MaxExamples = 10|} })")]
    [InlineData("Property.ForAllSizes(Ints, _ => { }, Growth.Linear, new ConjectureSettings { Seed = 1, {|CON119:Deadline = null|} })")]
    [InlineData("Property.ForAllSizes(Ints, _ => { }, settings: (new() { {|CON119:MaxExamples = 10|}, {|CON119:SaveExamples = false|} }))")]
    [InlineData("Property.ForAllSizes(Ints, _ => { }, settings: Shared with { {|CON119:MaxExamples = 10|} })")]
    [InlineData("Property.ForAllSizes(Ints, items => items.Length, (int _) => { }, settings: new() { {|CON119:MaxExamples = 10|} })")]
    public async Task IgnoredSetting_EmitsCon119(string call)
    {
        await VerifyAsync(call);
    }

    [Theory]
    [InlineData("Property.ForAllSizes(Ints, _ => { })")]
    [InlineData("Property.ForAllSizes(Ints, _ => { }, settings: null)")]
    [InlineData("Property.ForAllSizes(Ints, _ => { }, settings: new() { Seed = 1, UseCodeConstants = false })")]
    [InlineData("Property.ForAllSizes(Ints, _ => { }, settings: Shared with { Seed = 1 })")]
    [InlineData("Property.ForAllSizes(Ints, _ => { }, settings: Shared)")]
    [InlineData("Property.ForAll(Ints, _ => { }, new() { MaxExamples = 10 })")]
    public async Task UsedSettingOrOtherMethod_NoDiagnostic(string call)
    {
        await VerifyAsync(call);
    }

    [Fact]
    public async Task Message_NamesTheSetting()
    {
        await VerifyAsync(
            "Property.ForAllSizes(Ints, _ => { }, settings: new() { {|#0:MaxExamples = 10|} })",
            new DiagnosticResult(CON119Analyzer.Rule).WithLocation(0).WithArguments("MaxExamples"));
    }

    private static Task VerifyAsync(string call, params DiagnosticResult[] expected)
    {
        CSharpAnalyzerTest<CON119Analyzer, DefaultVerifier> test = new()
        {
            TestCode = $$"""
                using System.Threading.Tasks;
                using Conjecture;
                class Tests
                {
                    private static readonly Strategy<int> Ints = Strategy.Integers<int>(0, 9);
                    private static readonly ConjectureSettings Shared = new() { MaxExamples = 10 };
                    Task M() => {{call}};
                }
                """,
            ReferenceAssemblies = TestHelpers.EmptyNet10,
        };
        test.ExpectedDiagnostics.AddRange(expected);
        TestHelpers.AddRuntimeReferences(test.TestState.AdditionalReferences);
        return test.RunAsync();
    }
}
