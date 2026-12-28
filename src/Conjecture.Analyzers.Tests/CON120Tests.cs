// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Testing;
using Microsoft.CodeAnalysis.Testing;

namespace Conjecture.Analyzers.Tests;

public sealed class CON120Tests
{
    [Theory]
    [InlineData("StrategySize", "5, 1", "List<int>", "has a minimum of 5, but a maximum of 1")]
    [InlineData("StrategySize", "-1, 3", "int[]", "has a minimum of -1, but it can't be below 0")]
    [InlineData("StrategySize", "1, 3", "int", "needs an array, list, set or dictionary, and not int")]
    [InlineData("StrategySize", "1, 3", "int?", "needs an array, list, set or dictionary, and not int?")]
    [InlineData("StrategySize", "1, 3", "string", "needs an array, list, set or dictionary, and not string")]
    [InlineData("StrategySize", "1, 3", "KeyValuePair<int, int>", "needs an array, list, set or dictionary, and not KeyValuePair<int, int>")]
    [InlineData("StrategySize", "1, 3", "(int, int)", "needs an array, list, set or dictionary, and not (int, int)")]
    [InlineData("StrategyStringLength", "5, 1", "string", "has a minimum of 5, but a maximum of 1")]
    [InlineData("StrategyStringLength", "-1, 3", "string", "has a minimum of -1, but it can't be below 0")]
    [InlineData("StrategyStringLength", "1, 3", "int", "needs a string, and not int")]
    [InlineData("StrategyStringLength", "1, 3", "char[]", "needs a string, and not char[]")]
    public async Task DoesNotFit_EmitsCon120(string attribute, string limits, string type, string problem)
    {
        await VerifyAsync(
            $"[{{|#0:{attribute}({limits})|}}] {type}",
            $"[{{|#1:{attribute}({limits})|}}] {type}",
            $"[{{|#2:{attribute}({limits})|}}] {type}",
            [.. Enumerable.Range(0, 3).Select(i => new DiagnosticResult(CON120Analyzer.Rule).WithLocation(i).WithArguments(attribute, problem))]);
    }

    [Theory]
    [InlineData("StrategySize", "0, int.MaxValue", "List<int>")]
    [InlineData("StrategySize", "3, 3", "string[]")]
    [InlineData("StrategySize", "0, 0", "HashSet<int>")]
    [InlineData("StrategySize", "1, 3", "Dictionary<string, int>")]
    [InlineData("StrategySize", "1, 3", "IReadOnlyList<int>")]
    [InlineData("StrategySize", "1, 3", "SortedDictionary<int, int>")]
    [InlineData("StrategySize", "1, 3", "SortedSet<int>")]
    [InlineData("StrategySize", "1, 3", "System.ReadOnlyMemory<byte>")]
    [InlineData("StrategyStringLength", "0, 10", "string")]
    [InlineData("StrategyStringLength", "5, 5", "string")]
    public async Task Fits_NoDiagnostic(string attribute, string limits, string type)
    {
        var member = $"[{attribute}({limits})] {type}";
        await VerifyAsync(member, member, member);
    }

    private static Task VerifyAsync(string parameter, string recordParameter, string property, params DiagnosticResult[] expected)
    {
        CSharpAnalyzerTest<CON120Analyzer, DefaultVerifier> test = new()
        {
            TestCode = $$"""
                #nullable disable
                using System;
                using System.Collections.Generic;
                using Conjecture;
                public class Tests { public void P({{parameter}} x) { } }
                public record Order({{recordParameter}} X)
                {
                    {{property}} Y { get; init; }
                }
                """,
            ReferenceAssemblies = TestHelpers.EmptyNet10,
        };
        test.ExpectedDiagnostics.AddRange(expected);
        TestHelpers.AddRuntimeReferences(test.TestState.AdditionalReferences);
        return test.RunAsync(TestContext.Current.CancellationToken);
    }
}