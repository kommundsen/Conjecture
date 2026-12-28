// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Testing;
using Microsoft.CodeAnalysis.Testing;

namespace Conjecture.Analyzers.Tests;

public sealed class CON116Tests
{
    [Theory]
    [InlineData("1", "int x, int y", "has 1 argument, but the property has 2 parameters")]
    [InlineData("1, 2", "int x", "has 2 arguments, but the property has 1 parameter")]
    [InlineData("null", "int x", "has null for parameter 'x', which can't be made into int")]
    [InlineData("1", "string x", "has 1 for parameter 'x', which can't be made into string")]
    [InlineData("true", "int x", "has true for parameter 'x', which can't be made into int")]
    [InlineData("\"a\"", "Order x", "has \"a\" for parameter 'x', which can't be made into Order")]
    [InlineData("1, new[] { 1 }", "int x, List<string> y", "has {1} for parameter 'y', which can't be made into List<string>")]
    [InlineData("\"a\", \"b\"", "bool[] x, int y", "has \"a\" for parameter 'x', which can't be made into bool[]")]
    [InlineData("\"abc\"", "decimal x", "has \"abc\" for parameter 'x', which can't be made into decimal")]
    [InlineData("300", "byte x", "has 300 for parameter 'x', which can't be made into byte")]
    [InlineData("1.5", "int? x", "has 1.5 for parameter 'x', which can't be made into int?")]
    [InlineData("new[] { \"a\" }", "int[] x", "has {\"a\"} for parameter 'x', which can't be made into int[]")]
    [InlineData("new[] { \"a\", \"b\" }", "string x, string y", "has 1 argument, but the property has 2 parameters")]
    [InlineData("1, 2", "List<string> x", "has an item that can't be made into string")]
    [InlineData("\"2026-02-30\"", "DateOnly x", "has \"2026-02-30\" for parameter 'x', which can't be made into DateOnly")]
    [InlineData("\"2025-02-29\"", "DateTime? x", "has \"2025-02-29\" for parameter 'x', which can't be made into DateTime?")]
    [InlineData("\"soon\"", "DateTimeOffset x", "has \"soon\" for parameter 'x', which can't be made into DateTimeOffset")]
    [InlineData("\"25:00\"", "TimeOnly x", "has \"25:00\" for parameter 'x', which can't be made into TimeOnly")]
    [InlineData("\"25:00\"", "TimeSpan x", "has \"25:00\" for parameter 'x', which can't be made into TimeSpan")]
    [InlineData("\"1234\"", "Guid x", "has \"1234\" for parameter 'x', which can't be made into Guid")]
    [InlineData("new[] { \"2026-01-01\", \"2026-13-01\" }", "DateOnly[] x", "has {\"2026-01-01\", \"2026-13-01\"} for parameter 'x', which can't be made into DateOnly[]")]
    public async Task DoesNotFit_EmitsCon116(string arguments, string parameters, string problem)
    {
        await VerifyAsync($"{{|#0:Example({arguments})|}}", parameters, new DiagnosticResult(CON116Analyzer.Rule).WithLocation(0).WithArguments("Example", problem));
    }

    // AttributeValueTests has the same cases for when the test runs.
    [Theory]
    [InlineData("9.99, 5, \"0.1\"", "decimal x, decimal y, decimal z")]
    [InlineData("\"2026-02-28\", \"01:00\", \"x:y\"", "DateOnly x, TimeSpan? y, Uri z")]
    [InlineData("new[] { 1, 2 }, new[] { \"2026-01-01\" }, new[] { 1 }", "List<int> x, DateOnly[] y, ISet<decimal> z")]
    [InlineData("1, 1, 'a', DayOfWeek.Monday, 1, 0.1f", "long x, int? y, int z, DayOfWeek d, DayOfWeek e, double f")]
    [InlineData("null", "string? x")]
    [InlineData("\" -1.50 \", \"1e3\", \"NaN\"", "decimal x, int y, double z")]
    [InlineData("\"2.0\", \"-128\", 255", "int x, sbyte y, byte z")]
    [InlineData("new[] { \"a\", \"b\" }", "string[] x")]
    [InlineData("new[] { \"2026-01-01\" }", "List<DateOnly> x")]
    [InlineData("null", "int? x")]
    [InlineData("\"a\", \"b\"", "string[] x")]
    [InlineData("new[] { 1, 2 }", "object x")]
    [InlineData("1, 2, 3", "List<int> x")]
    [InlineData("new[] { 1, 2 }, new[] { 1 }", "Queue<int> x, ReadOnlyMemory<byte> y")]
    [InlineData("typeof(int), true", "Type x, bool y")]
    [InlineData("\"28 Feb 2026\", \"9:30 PM\", \"12:00:00.123456789\"", "DateOnly x, TimeOnly y, TimeOnly z")]
    [InlineData("\"2026-02-28T12:00:00Z\", \"2026-02-28T12:00:00+01:00\"", "DateTime x, DateTimeOffset y")]
    [InlineData("\"1.02:03:04\", \"{0f8fad5b-d9cb-469f-a165-70867728950e}\"", "TimeSpan x, Guid y")]
    public async Task Fits_NoDiagnostic(string arguments, string parameters)
    {
        await VerifyAsync($"Example({arguments})", parameters);
    }

    [Theory]
    [InlineData("IEnumerable<Order>", "Order x")]
    [InlineData("Order[]", "Order x")]
    [InlineData("List<Order>", "object x")]
    [InlineData("IEnumerable<int>", "int? x")]
    [InlineData("IEnumerable<string>", "string? x")]
    [InlineData("IEnumerable<List<int>>", "IReadOnlyList<int> x")]
    [InlineData("IEnumerable<(Order, int)>", "Order x, int? y")]
    [InlineData("IEnumerable<(Order First, int Second)>", "(Order, int) x")]
    [InlineData("IEnumerable<(int, int, int, int, int, int, int, int, Order)>", "int a, int b, int c, int d, int e, int f, int g, int h, Order i")]
    public async Task MethodFits_NoDiagnostic(string returned, string parameters)
    {
        await VerifyAsync("ExamplesFromMethod(nameof(Values))", parameters, $"private static {returned} Values() => throw new Exception();");
    }

    [Theory]
    [InlineData("static IEnumerable<int> Values()", "Order x", "'Values' returns IEnumerable<int> and not IEnumerable<Order>")]
    [InlineData("static IEnumerable<int> Values()", "long x", "'Values' returns IEnumerable<int> and not IEnumerable<long>")]
    [InlineData("static IEnumerable<int?> Values()", "int x", "'Values' returns IEnumerable<int?> and not IEnumerable<int>")]
    [InlineData("static Order Values()", "Order x", "'Values' returns Order and not IEnumerable<Order>")]
    [InlineData("static IEnumerable<object[]> Values()", "Order x, int y", "'Values' returns IEnumerable<object[]> and not IEnumerable<(Order x, int y)>")]
    [InlineData("static IEnumerable<(int, Order)> Values()", "Order x, int y", "'Values' returns IEnumerable<(int, Order)> and not IEnumerable<(Order x, int y)>")]
    [InlineData("static IEnumerable<(Order, int)> Values()", "Order x", "'Values' returns IEnumerable<(Order, int)> and not IEnumerable<Order>")]
    [InlineData("static IEnumerable<Order> Values(int count)", "Order x", "'Values' has parameters")]
    [InlineData("IEnumerable<Order> Values()", "Order x", "'Values' isn't static")]
    [InlineData("static IEnumerable<Order> Other()", "Order x", "'Tests' has no method 'Values'")]
    public async Task MethodDoesNotFit_EmitsCon116(string method, string parameters, string problem)
    {
        await VerifyAsync(
            "{|#0:ExamplesFromMethod(\"Values\")|}",
            parameters,
            $"private {method} => throw new Exception();",
            new DiagnosticResult(CON116Analyzer.Rule).WithLocation(0).WithArguments("ExamplesFromMethod", $"can't be used, because {problem}"));
    }

    [Fact]
    public async Task MethodForNoParameters_EmitsCon116()
    {
        await VerifyAsync(
            "{|#0:ExamplesFromMethod(\"Values\")|}",
            "",
            "private static IEnumerable<int> Values() => throw new Exception();",
            new DiagnosticResult(CON116Analyzer.Rule).WithLocation(0).WithArguments("ExamplesFromMethod", "needs a property with parameters"));
    }

    private static Task VerifyAsync(string attribute, string parameters, params DiagnosticResult[] expected)
    {
        return VerifyAsync(attribute, parameters, "", expected);
    }

    private static Task VerifyAsync(string attribute, string parameters, string member, params DiagnosticResult[] expected)
    {
        CSharpAnalyzerTest<CON116Analyzer, DefaultVerifier> test = new()
        {
            TestCode = $$"""
                #nullable enable
                using System;
                using System.Collections.Generic;
                using Conjecture;
                public record Order(int Id);
                public class Tests { [{{attribute}}] public void P({{parameters}}) { } {{member}} }
                """,
            ReferenceAssemblies = TestHelpers.EmptyNet10,
        };
        test.ExpectedDiagnostics.AddRange(expected);
        TestHelpers.AddRuntimeReferences(test.TestState.AdditionalReferences);
        test.TestState.AdditionalReferences.Add(MetadataReference.CreateFromFile(typeof(Uri).Assembly.Location));
        return test.RunAsync(TestContext.Current.CancellationToken);
    }
}