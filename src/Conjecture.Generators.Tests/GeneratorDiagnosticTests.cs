// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Collections.Immutable;
using System.IO;
using System.Linq;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Conjecture.Generators.Tests;

public sealed class GeneratorDiagnosticTests
{
    // --- CON200: no accessible constructor ---

    [Fact]
    public void NoAccessibleConstructor_EmitsCon200()
    {
        var source = """
            using Conjecture;
            namespace MyApp;
            [GenerateStrategy] public partial class Hidden { private Hidden() { } }
            """;

        var diagnostics = GetGeneratorDiagnostics(source);

        Assert.Contains(diagnostics, d => d.Id == DiagnosticDescriptors.Con200.Id);
    }

    [Fact]
    public void NoAccessibleConstructor_Con200IsError()
    {
        var source = """
            using Conjecture;
            namespace MyApp;
            [GenerateStrategy] public partial class Hidden { private Hidden() { } }
            """;

        var diagnostics = GetGeneratorDiagnostics(source);
        var hyp200 = diagnostics.FirstOrDefault(d => d.Id == DiagnosticDescriptors.Con200.Id);

        Assert.NotNull(hyp200);
        Assert.Equal(DiagnosticSeverity.Error, hyp200.Severity);
    }

    [Fact]
    public void NoAccessibleConstructor_NoSourceGenerated()
    {
        var source = """
            using Conjecture;
            namespace MyApp;
            [GenerateStrategy] public partial class Hidden { private Hidden() { } }
            """;

        (var trees, _, _) = RunGenerator(source);

        Assert.Empty(trees);
    }

    // --- CON201: type not partial ---

    [Fact]
    public void NonPartialType_EmitsCon201()
    {
        var source = """
            using Conjecture;
            namespace MyApp;
            [GenerateStrategy] public class Solid { public Solid(int x) { } }
            """;

        var diagnostics = GetGeneratorDiagnostics(source);

        Assert.Contains(diagnostics, d => d.Id == DiagnosticDescriptors.Con201.Id);
    }

    [Fact]
    public void NonPartialType_Con201IsError()
    {
        var source = """
            using Conjecture;
            namespace MyApp;
            [GenerateStrategy] public class Solid { public Solid(int x) { } }
            """;

        var diagnostics = GetGeneratorDiagnostics(source);
        var hyp201 = diagnostics.FirstOrDefault(d => d.Id == DiagnosticDescriptors.Con201.Id);

        Assert.NotNull(hyp201);
        Assert.Equal(DiagnosticSeverity.Error, hyp201.Severity);
    }

    [Fact]
    public void NonPartialType_NoSourceGenerated()
    {
        var source = """
            using Conjecture;
            namespace MyApp;
            [GenerateStrategy] public class Solid { public Solid(int x) { } }
            """;

        (var trees, _, _) = RunGenerator(source);

        Assert.Empty(trees);
    }

    // --- CON202: unsupported member type ---

    [Fact]
    public void UnsupportedMemberType_EmitsCon202()
    {
        var source = """
            using Conjecture;
            namespace MyApp;
            public class Custom {}
            [GenerateStrategy] public partial record W(Custom Item);
            """;

        var diagnostics = GetGeneratorDiagnostics(source);

        Assert.Contains(diagnostics, d => d.Id == DiagnosticDescriptors.Con202.Id);
    }

    [Fact]
    public void UnsupportedMemberType_Con202IsWarning()
    {
        var source = """
            using Conjecture;
            namespace MyApp;
            public class Custom {}
            [GenerateStrategy] public partial record W(Custom Item);
            """;

        var diagnostics = GetGeneratorDiagnostics(source);
        var hyp202 = diagnostics.FirstOrDefault(d => d.Id == DiagnosticDescriptors.Con202.Id);

        Assert.NotNull(hyp202);
        Assert.Equal(DiagnosticSeverity.Warning, hyp202.Severity);
    }

    // --- Valid types produce no diagnostics ---

    [Fact]
    public void ValidRecord_ProducesNoDiagnostics()
    {
        var source = """
            using Conjecture;
            namespace MyApp;
            [GenerateStrategy] public partial record Point(int X, int Y);
            """;

        var diagnostics = GetGeneratorDiagnostics(source);

        Assert.Empty(diagnostics);
    }

    [Fact]
    public void ValidClass_ProducesNoDiagnostics()
    {
        var source = """
            using Conjecture;
            namespace MyApp;
            [GenerateStrategy] public partial class Box { public Box(int value) { } }
            """;

        var diagnostics = GetGeneratorDiagnostics(source);

        Assert.Empty(diagnostics);
    }

    // --- helpers ---

    private static ImmutableArray<Diagnostic> GetGeneratorDiagnostics(string source)
    {
        (_, _, var diagnostics) = RunGenerator(source);
        return diagnostics;
    }

    private static (ImmutableArray<SyntaxTree> GeneratedTrees, Compilation Output, ImmutableArray<Diagnostic> GeneratorDiagnostics) RunGenerator(string source)
    {
        var runtimeDir = Path.GetDirectoryName(typeof(object).Assembly.Location)!;
        var inputCompilation = CSharpCompilation.Create(
            assemblyName: "TestAssembly",
            syntaxTrees: [CSharpSyntaxTree.ParseText(source)],
            references:
            [
                MetadataReference.CreateFromFile(typeof(object).Assembly.Location),
                MetadataReference.CreateFromFile(Path.Combine(runtimeDir, "System.Runtime.dll")),
                MetadataReference.CreateFromFile(Path.Combine(runtimeDir, "System.Collections.dll")),
                MetadataReference.CreateFromFile(typeof(Conjecture.GenerateStrategyAttribute).Assembly.Location),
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