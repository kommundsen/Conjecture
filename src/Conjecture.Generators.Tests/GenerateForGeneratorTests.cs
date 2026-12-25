// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Collections.Immutable;
using System.IO;
using System.Linq;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Conjecture.Generators.Tests;

public sealed class GenerateForGeneratorTests
{
    [Fact]
    public void Record_WithPrimitiveFields_EmitsStrategyRegistrationFile()
    {
        (var trees, _, _) = RunGenerator(
            "using Conjecture; namespace MyApp; [GenerateStrategy] public partial record Order(int Id, string Name);");

        var tree = trees.FirstOrDefault(
            t => t.FilePath.EndsWith("StrategyRegistration.g.cs", StringComparison.OrdinalIgnoreCase));
        Assert.NotNull(tree);
    }

    [Fact]
    public void Record_WithPrimitiveFields_EmittedCodeContainsModuleInitializer()
    {
        var text = GetGeneratedText(
            "using Conjecture; namespace MyApp; [GenerateStrategy] public partial record Order(int Id, string Name);",
            "StrategyRegistration.g.cs");

        Assert.Contains("[ModuleInitializer]", text);
    }

    [Fact]
    public void Record_WithPrimitiveFields_EmittedCodeRegistersProviderForRecordType()
    {
        var text = GetGeneratedText(
            "using Conjecture; namespace MyApp; [GenerateStrategy] public partial record Order(int Id, string Name);",
            "StrategyRegistration.g.cs");

        Assert.Contains("typeof(global::MyApp.Order)", text);
    }

    [Fact]
    public void Record_WithPrimitiveFields_EmittedCodeRegistersStrategyProviderFactory()
    {
        var text = GetGeneratedText(
            "using Conjecture; namespace MyApp; [GenerateStrategy] public partial record Order(int Id, string Name);",
            "StrategyRegistration.g.cs");

        Assert.Contains("OrderStrategyProvider", text);
    }

    [Fact]
    public void Struct_WithInitProperties_EmitsRegistryEntry()
    {
        var text = GetGeneratedText(
            "using Conjecture; namespace MyApp; [GenerateStrategy] public partial struct Point { public int X { get; init; } public int Y { get; init; } }",
            "StrategyRegistration.g.cs");

        Assert.Contains("typeof(global::MyApp.Point)", text);
        Assert.Contains("PointStrategyProvider", text);
    }

    [Fact]
    public void Class_WithConstructorParameters_EmitsRegistryEntry()
    {
        var text = GetGeneratedText(
            "using Conjecture; namespace MyApp; [GenerateStrategy] public partial class Box { public Box(int Width, int Height) {} }",
            "StrategyRegistration.g.cs");

        Assert.Contains("typeof(global::MyApp.Box)", text);
        Assert.Contains("BoxStrategyProvider", text);
    }

    [Fact]
    public void TwoGenerateStrategyTypes_BothEntriesPresentInRegistry()
    {
        var text = GetGeneratedText(
            "using Conjecture; namespace MyApp; [GenerateStrategy] public partial record Order(int Id); [GenerateStrategy] public partial record Product(string Name);",
            "StrategyRegistration.g.cs");

        Assert.Contains("typeof(global::MyApp.Order)", text);
        Assert.Contains("typeof(global::MyApp.Product)", text);
    }

    [Fact]
    public void TypeWithoutGenerateStrategyAttribute_EmitsNoRegistryFile()
    {
        (var trees, _, _) = RunGenerator(
            "namespace MyApp; public class Plain { public int X { get; set; } }");

        var tree = trees.FirstOrDefault(
            t => t.FilePath.EndsWith("StrategyRegistration.g.cs", StringComparison.OrdinalIgnoreCase));
        Assert.Null(tree);
    }

    [Fact]
    public void Record_WithPrimitiveFields_GeneratedCodeCompilesWithoutErrors()
    {
        // Include a hand-written OrderStrategyProvider so the StrategyRegistration.g.cs reference compiles independently of StrategyProviderGenerator.
        var source = """
            using Conjecture;
            namespace MyApp;
            [GenerateStrategy] public partial record Order(int Id, string Name);
            public sealed class OrderStrategyProvider : global::Conjecture.IStrategyProvider<Order>
            {
                public global::Conjecture.Strategy<Order> Create() =>
                    global::Conjecture.Strategy.Compose<Order>(ctx => new Order(0, ""));
            }
            """;
        (_, var output, _) = RunGenerator(source);

        var errors = output.GetDiagnostics()
            .Where(static d => d.Severity == DiagnosticSeverity.Error)
            .ToImmutableArray();
        Assert.Empty(errors);
    }

    private static string GetGeneratedText(string source, string fileName)
    {
        (var trees, _, _) = RunGenerator(source);
        var tree = trees.FirstOrDefault(
            t => t.FilePath.EndsWith(fileName, StringComparison.OrdinalIgnoreCase));
        Assert.NotNull(tree);
        return tree.GetText().ToString();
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
                MetadataReference.CreateFromFile(typeof(Conjecture.GenerateStrategyAttribute).Assembly.Location),
            ],
            options: new CSharpCompilationOptions(
                OutputKind.DynamicallyLinkedLibrary,
                nullableContextOptions: NullableContextOptions.Enable));

        GeneratorDriver driver = CSharpGeneratorDriver.Create(new GenerateForGenerator());
        var result = driver.RunGenerators(inputCompilation).GetRunResult();

        Compilation outputCompilation = inputCompilation.AddSyntaxTrees(result.GeneratedTrees);
        return (result.GeneratedTrees, outputCompilation, result.Diagnostics);
    }
}