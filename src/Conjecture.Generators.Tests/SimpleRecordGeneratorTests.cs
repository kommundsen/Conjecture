// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Collections.Immutable;
using System.IO;
using System.Linq;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Conjecture.Generators.Tests;

public sealed class SimpleRecordGeneratorTests
{
    [Fact]
    public void ArbitraryRecord_GeneratesFileNamedTypeNameG()
    {
        (var trees, _) = RunGenerator(
            "using Conjecture.Core; namespace MyApp; [Arbitrary] public partial record Point(int X, int Y);");

        var generated = trees.FirstOrDefault(t => t.FilePath.EndsWith("Point.g.cs", StringComparison.OrdinalIgnoreCase));
        Assert.NotNull(generated);
    }

    [Fact]
    public void ArbitraryRecord_GeneratedClassIsInternalSealedNamedTypeNameArbitrary()
    {
        var text = GetGeneratedText(
            "using Conjecture.Core; namespace MyApp; [Arbitrary] public partial record Point(int X, int Y);",
            "Point.g.cs");

        Assert.Contains("internal sealed class PointArbitrary", text);
    }

    [Fact]
    public void ArbitraryRecord_GeneratedClassImplementsIStrategyProviderOfT()
    {
        var text = GetGeneratedText(
            "using Conjecture.Core; namespace MyApp; [Arbitrary] public partial record Point(int X, int Y);",
            "Point.g.cs");

        Assert.Contains("IStrategyProvider<", text);
    }

    [Fact]
    public void ArbitraryRecord_GeneratedCreateUsesStrategiesCompose()
    {
        var text = GetGeneratedText(
            "using Conjecture.Core; namespace MyApp; [Arbitrary] public partial record Point(int X, int Y);",
            "Point.g.cs");

        Assert.Contains("Strategy.Compose<", text);
    }

    [Fact]
    public void ArbitraryRecord_GeneratedCreateUsesGenIntegersForIntParams()
    {
        var text = GetGeneratedText(
            "using Conjecture.Core; namespace MyApp; [Arbitrary] public partial record Point(int X, int Y);",
            "Point.g.cs");

        Assert.Contains("Strategy.Integers<int>()", text);
    }

    [Fact]
    public void ArbitraryRecord_OutputCompilationHasNoErrors()
    {
        (_, var output) = RunGenerator(
            "using Conjecture.Core; namespace MyApp; [Arbitrary] public partial record Point(int X, int Y);");

        var errors = output.GetDiagnostics()
            .Where(d => d.Severity == DiagnosticSeverity.Error);
        Assert.Empty(errors);
    }

    private static string GetGeneratedText(string source, string fileName)
    {
        (var trees, _) = RunGenerator(source);
        var tree = trees.FirstOrDefault(
            t => t.FilePath.EndsWith(fileName, StringComparison.OrdinalIgnoreCase));
        Assert.NotNull(tree);
        return tree.GetText().ToString();
    }

    private static (ImmutableArray<SyntaxTree> GeneratedTrees, Compilation Output) RunGenerator(string source)
    {
        var runtimeDir = Path.GetDirectoryName(typeof(object).Assembly.Location)!;
        var inputCompilation = CSharpCompilation.Create(
            assemblyName: "TestAssembly",
            syntaxTrees: [CSharpSyntaxTree.ParseText(source)],
            references:
            [
                MetadataReference.CreateFromFile(typeof(object).Assembly.Location),
                MetadataReference.CreateFromFile(Path.Combine(runtimeDir, "System.Runtime.dll")),
                MetadataReference.CreateFromFile(typeof(Conjecture.Core.ArbitraryAttribute).Assembly.Location),
            ],
            options: new CSharpCompilationOptions(
                OutputKind.DynamicallyLinkedLibrary,
                nullableContextOptions: NullableContextOptions.Enable));

        GeneratorDriver driver = CSharpGeneratorDriver.Create(new ArbitraryGenerator());
        var result = driver.RunGenerators(inputCompilation).GetRunResult();

        Compilation outputCompilation = inputCompilation.AddSyntaxTrees(result.GeneratedTrees);
        return (result.GeneratedTrees, outputCompilation);
    }
}