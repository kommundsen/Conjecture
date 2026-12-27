// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Collections.Immutable;
using System.IO;
using System.Linq;

using Conjecture;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Conjecture.Generators.Tests;

public sealed class ConstraintAttributeTests
{
    [Fact]
    public void StrategyRange_OnInt_EmitsBoundedIntegers()
    {
        var text = GetGeneratedText(
            """
            using System.ComponentModel.DataAnnotations;
            using Conjecture;
            namespace MyApp;
            [GenerateStrategy] public partial record R([StrategyRange(0, 100)] int Count);
            """,
            "R.g.cs");

        Assert.Contains("InRange<global::System.Int32>(0L, 100L)", text);
    }

    [Fact]
    public void StrategyRange_OnDecimal_EmitsBoundedDecimals()
    {
        var text = GetGeneratedText(
            """
            using System.ComponentModel.DataAnnotations;
            using Conjecture;
            namespace MyApp;
            [GenerateStrategy] public partial record R([StrategyRange(0.01, 999.99)] decimal Total);
            """,
            "R.g.cs");

        Assert.Contains("InRange<global::System.Decimal>(0.01D, 999.99D)", text);
    }

    [Fact]
    public void StringLength_DataAnnotation_EmitsBoundedStrings()
    {
        var text = GetGeneratedText(
            """
            using System.ComponentModel.DataAnnotations;
            using Conjecture;
            namespace MyApp;
            [GenerateStrategy] public partial record R([StringLength(50, MinimumLength = 1)] string Name);
            """,
            "R.g.cs");

        Assert.Contains("Strategy.Strings(minLength: 1, maxLength: 50)", text);
    }

    [Fact]
    public void Required_OnNullableReference_EmitsNonNullableString()
    {
        var text = GetGeneratedText(
            """
            using System.ComponentModel.DataAnnotations;
            using Conjecture;
            namespace MyApp;
            [GenerateStrategy] public partial record R([Required] string? Customer);
            """,
            "R.g.cs");

        Assert.Contains("Strategy<string>", text);
        Assert.DoesNotContain("Strategy<string?>", text);
        Assert.DoesNotContain("OrNull(", text);
    }

    [Fact]
    public void StrategyRange_WinsOver_RangeDataAnnotation()
    {
        var text = GetGeneratedText(
            """
            using System.ComponentModel.DataAnnotations;
            using Conjecture;
            namespace MyApp;
            [GenerateStrategy] public partial record R([StrategyRange(0, 10)] [Range(5, 20)] int Score);
            """,
            "R.g.cs");

        Assert.Contains("InRange<global::System.Int32>(0L, 10L)", text);
    }

    [Theory]
    [InlineData("[StrategyRange(9007199254740993, long.MaxValue)] long Value", "InRange<global::System.Int64>(9007199254740993L, 9223372036854775807L)")]
    [InlineData("[StrategyRange(0, ulong.MaxValue)] ulong Value", "InRange<global::System.UInt64>(0UL, 18446744073709551615UL)")]
    [InlineData("[StrategyRange(0, double.PositiveInfinity)] double Value", "InRange<global::System.Double>(0D, double.PositiveInfinity)")]
    [InlineData("[StrategyRange(1, 2)] int? Value", "OrNull(global::Conjecture.Generated.StrategyRegistry.InRange<global::System.Int32>(1L, 2L))")]
    [InlineData("[StrategyRange(1, 2)] System.Int128 Value", "InRange<global::System.Int128>(1L, 2L)")]
    [InlineData("""[StrategyRange("2026-01-01", "2026-12-31")] System.DateOnly Value""", """InRange<global::System.DateOnly>("2026-01-01", "2026-12-31")""")]
    [InlineData("[Range(0, double.MaxValue)] decimal Value", "InValidRange<global::System.Decimal>(0D, 1.7976931348623157E+308D)")]
    [InlineData("""[Range(typeof(decimal), "0.1", "0.2")] decimal Value""", """InValidRange<global::System.Decimal>("0.1", "0.2")""")]
    [InlineData("""[StrategyRegex("a", UnicodeCoverage = UnicodeCoverage.Full)] string Value""", "UnicodeCoverage = global::Conjecture.UnicodeCoverage.Full")]
    public void Limits_EmitExactValuesThatCompile(string parameter, string expected)
    {
        var (trees, output, _) = RunGenerator(
            $"""
            using System.ComponentModel.DataAnnotations;
            using Conjecture;
            namespace MyApp;
            [GenerateStrategy] public partial record R({parameter});
            """,
            MetadataReference.CreateFromFile(typeof(System.ComponentModel.DataAnnotations.RangeAttribute).Assembly.Location));

        Assert.Contains(expected, trees.Single().GetText().ToString());
        Assert.DoesNotContain(output.GetDiagnostics(), d => d.Severity == DiagnosticSeverity.Error);
    }

    [Fact]
    public void NoConstraintAttribute_EmitsUnboundedPrimitive()
    {
        var text = GetGeneratedText(
            """
            using Conjecture;
            namespace MyApp;
            [GenerateStrategy] public partial record R(int Count);
            """,
            "R.g.cs");

        Assert.Contains("Strategy.Integers<int>()", text);
    }

    [Theory]
    [InlineData("""[StrategyRegex(@"^\d"" ?$")] string Code""")]
    [InlineData("""[property: StrategyRegex(@"^\d"" ?$")] string Code""")]
    public void StrategyRegex_EmitsMatchingThatCompiles(string parameter)
    {
        var (trees, output, diagnostics) = RunGenerator(
            $"""
            using Conjecture;
            namespace MyApp;
            [GenerateStrategy] public partial record R({parameter});
            """);

        Assert.Empty(diagnostics);
        Assert.Contains("""Matching("^\\d\" ?$")""", trees.Single().GetText().ToString());
        Assert.DoesNotContain(output.GetDiagnostics(), d => d.Severity == DiagnosticSeverity.Error);
    }

    private static string GetGeneratedText(string source, string fileName)
    {
        (var trees, _, _) = RunGenerator(source);
        var tree = trees.FirstOrDefault(
            t => t.FilePath.EndsWith(fileName, StringComparison.OrdinalIgnoreCase));
        Assert.NotNull(tree);
        return tree.GetText().ToString();
    }

    private static (ImmutableArray<SyntaxTree> GeneratedTrees, Compilation Output, ImmutableArray<Diagnostic> GeneratorDiagnostics) RunGenerator(
        string source,
        params MetadataReference[] extraReferences)
    {
        var runtimeDir = Path.GetDirectoryName(typeof(object).Assembly.Location)!;
        var inputCompilation = CSharpCompilation.Create(
            assemblyName: "TestAssembly",
            syntaxTrees: [CSharpSyntaxTree.ParseText(source)],
            references:
            [
                MetadataReference.CreateFromFile(typeof(object).Assembly.Location),
                MetadataReference.CreateFromFile(Path.Combine(runtimeDir, "System.Runtime.dll")),
                MetadataReference.CreateFromFile(Path.Combine(runtimeDir, "System.ComponentModel.DataAnnotations.dll")),
                MetadataReference.CreateFromFile(Path.Combine(runtimeDir, "System.Text.RegularExpressions.dll")),
                MetadataReference.CreateFromFile(typeof(Conjecture.GenerateStrategyAttribute).Assembly.Location),
                .. extraReferences,
            ],
            options: new CSharpCompilationOptions(
                OutputKind.DynamicallyLinkedLibrary,
                nullableContextOptions: NullableContextOptions.Enable));

        GeneratorDriver driver = CSharpGeneratorDriver.Create(new StrategyProviderGenerator());
        var result = driver.RunGenerators(inputCompilation).GetRunResult();

        Compilation outputCompilation = inputCompilation.AddSyntaxTrees(result.GeneratedTrees);
        return (result.GeneratedTrees, outputCompilation, result.Diagnostics);
    }
}