// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Testing;
using Microsoft.CodeAnalysis.Testing;

namespace Conjecture.Analyzers.Tests;

public sealed class CON117Tests
{
    [Theory]
    [InlineData("0, 300", "byte", "has 300, but byte goes from 0 to 255")]
    [InlineData("-5, 5", "uint", "has -5, but uint goes from 0 to 4294967295")]
    [InlineData("-5, 5", "uint?", "has -5, but uint goes from 0 to 4294967295")]
    [InlineData("0.5, 1.5", "int", "has 0.5, but int has only whole numbers")]
    [InlineData("0.5, 1.5", "System.Numerics.BigInteger", "has 0.5, but BigInteger has only whole numbers")]
    [InlineData("5, 1", "System.Numerics.BigInteger", "has a minimum of 5, but a maximum of 1")]
    [InlineData("0, double.PositiveInfinity", "long", "has Infinity, but long goes from -9223372036854775808 to 9223372036854775807")]
    [InlineData("0, 100000", "Half", "has 100000, but Half goes from -65504 to 65504")]
    [InlineData("0, 1e30", "decimal", "has 1E+30, but decimal goes from -79228162514264337593543950335 to 79228162514264337593543950335")]
    [InlineData("\"0\", \"256\"", "byte", "has \"256\", but byte goes from 0 to 255")]
    [InlineData("\"a\", \"b\"", "decimal", "has \"a\", but that isn't a number")]
    [InlineData("5, 1", "int", "has a minimum of 5, but a maximum of 1")]
    [InlineData("1, 5", "DateOnly", "needs text for DateOnly, such as \"2026-12-31\"")]
    [InlineData("1, 5", "TimeSpan", "needs text for TimeSpan, such as \"09:30\"")]
    [InlineData("\"2026-01-01\", \"2026-02-30\"", "DateOnly", "has \"2026-02-30\", which can't be made into DateOnly")]
    [InlineData("1, 5", "string", "needs a number, date or time, and not string")]
    public async Task DoesNotFit_EmitsCon117(string limits, string type, string problem)
    {
        await VerifyAsync(
            $"[{{|#0:StrategyRange({limits})|}}] {type}",
            $"[{{|#1:StrategyRange({limits})|}}] {type}",
            $"[{{|#2:StrategyRange({limits})|}}] {type}",
            [.. Enumerable.Range(0, 3).Select(i => new DiagnosticResult(CON117Analyzer.Rule).WithLocation(i).WithArguments(problem))]);
    }

    // RangeStrategiesTests has similar cases for when the test runs.
    [Theory]
    [InlineData("0, 255", "byte")]
    [InlineData("long.MinValue, long.MaxValue", "long")]
    [InlineData("0, ulong.MaxValue", "ulong")]
    [InlineData("1.0, 2.0", "int?")]
    [InlineData("0, double.PositiveInfinity", "float")]
    [InlineData("\"-79228162514264337593543950335\", \"79228162514264337593543950335\"", "decimal")]
    [InlineData("\"0.1\", \"1e3\"", "decimal")]
    [InlineData("\"0\", \"340282366920938463463374607431768211455\"", "UInt128")]
    [InlineData("\"-1000000000000000000000000000000000000000000\", \"5\"", "System.Numerics.BigInteger?")]
    [InlineData("\"2026-01-01\", \"2026-12-31\"", "DateOnly")]
    [InlineData("\"-01:00\", \"01:00\"", "TimeSpan?")]
    public async Task Fits_NoDiagnostic(string limits, string type)
    {
        var member = $"[StrategyRange({limits})] {type}";
        await VerifyAsync(member, member, member);
    }

    private static Task VerifyAsync(string parameter, string recordParameter, string property, params DiagnosticResult[] expected)
    {
        CSharpAnalyzerTest<CON117Analyzer, DefaultVerifier> test = new()
        {
            TestCode = $$"""
                #nullable disable
                using System;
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