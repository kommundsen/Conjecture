// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Collections.Immutable;
using System.IO;
using System.Linq;

using Conjecture.Core;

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
            using Conjecture.Core;
            namespace MyApp;
            [Arbitrary] public partial record R([StrategyRange(0, 100)] int Count);
            """,
            "R.g.cs");

        Assert.Contains("Strategy.Integers<int>(0, 100)", text);
    }

    [Fact]
    public void StrategyRange_OnDecimal_EmitsBoundedDecimals()
    {
        var text = GetGeneratedText(
            """
            using System.ComponentModel.DataAnnotations;
            using Conjecture.Core;
            namespace MyApp;
            [Arbitrary] public partial record R([StrategyRange(0.01, 999.99)] decimal Total);
            """,
            "R.g.cs");

        Assert.Contains("Strategy.Decimals(0.01m, 999.99m)", text);
    }

    [Fact]
    public void StringLength_DataAnnotation_EmitsBoundedStrings()
    {
        var text = GetGeneratedText(
            """
            using System.ComponentModel.DataAnnotations;
            using Conjecture.Core;
            namespace MyApp;
            [Arbitrary] public partial record R([StringLength(50, MinimumLength = 1)] string Name);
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
            using Conjecture.Core;
            namespace MyApp;
            [Arbitrary] public partial record R([Required] string? Customer);
            """,
            "R.g.cs");

        Assert.Contains("Strategy<string>", text);
        Assert.DoesNotContain("Strategy<string?>", text);
        Assert.DoesNotContain("Strategy.Nullable(", text);
    }

    [Fact]
    public void StrategyRange_WinsOver_RangeDataAnnotation()
    {
        var text = GetGeneratedText(
            """
            using System.ComponentModel.DataAnnotations;
            using Conjecture.Core;
            namespace MyApp;
            [Arbitrary] public partial record R([StrategyRange(0, 10)] [Range(5, 20)] int Score);
            """,
            "R.g.cs");

        Assert.Contains("Strategy.Integers<int>(0, 10)", text);
    }

    [Fact]
    public void NoConstraintAttribute_EmitsUnboundedPrimitive()
    {
        var text = GetGeneratedText(
            """
            using Conjecture.Core;
            namespace MyApp;
            [Arbitrary] public partial record R(int Count);
            """,
            "R.g.cs");

        Assert.Contains("Strategy.Integers<int>()", text);
    }

    [Theory]
    [InlineData("""[StrategyRegex(@"^\d"" ?$")] string Code""")]
    [InlineData("""[property: StrategyRegex(@"^\d"" ?$")] string Code""")]
    public void StrategyRegex_WithRegexPackage_EmitsMatchingThatCompiles(string parameter)
    {
        var (trees, output, diagnostics) = RunGenerator(
            $"""
            using Conjecture.Core;
            namespace MyApp;
            [Arbitrary] public partial record R({parameter});
            """,
            MetadataReference.CreateFromFile(typeof(RegexStrategyExtensions).Assembly.Location));

        Assert.Empty(diagnostics);
        Assert.Contains("""Matching("^\\d\" ?$")""", trees.Single().GetText().ToString());
        Assert.DoesNotContain(output.GetDiagnostics(), d => d.Severity == DiagnosticSeverity.Error);
    }

    [Fact]
    public void StrategyRegex_WithoutRegexPackage_ReportsCon206()
    {
        var (trees, _, diagnostics) = RunGenerator(
            """
            using Conjecture.Core;
            namespace MyApp;
            [Arbitrary] public partial record R([StrategyRegex("^a+$")] string Code);
            """);

        var error = Assert.Single(diagnostics);
        Assert.Equal("CON206", error.Id);
        Assert.Equal(DiagnosticSeverity.Error, error.Severity);
        Assert.Contains("Conjecture.Regex", error.GetMessage());
        Assert.Empty(trees);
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
                MetadataReference.CreateFromFile(typeof(Conjecture.Core.ArbitraryAttribute).Assembly.Location),
                .. extraReferences,
            ],
            options: new CSharpCompilationOptions(
                OutputKind.DynamicallyLinkedLibrary,
                nullableContextOptions: NullableContextOptions.Enable));

        GeneratorDriver driver = CSharpGeneratorDriver.Create(new ArbitraryGenerator());
        var result = driver.RunGenerators(inputCompilation).GetRunResult();

        Compilation outputCompilation = inputCompilation.AddSyntaxTrees(result.GeneratedTrees);
        return (result.GeneratedTrees, outputCompilation, result.Diagnostics);
    }
}