// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Collections.Immutable;
using System.IO;
using System.Linq;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Conjecture.Generators.Tests;

public sealed class StrategyProviderGeneratorHierarchyTests
{
    [Fact]
    public void AbstractBaseWithTwoConcreteSubtypes_GeneratesSourceFileForEachBase()
    {
        var source = """
            using Conjecture;

            namespace MyApp;

            [GenerateStrategy]
            public abstract partial class Animal { }

            [GenerateStrategy]
            public partial class Dog : Animal { }

            [GenerateStrategy]
            public partial class Cat : Animal { }
            """;

        (var trees, _, _) = RunGenerator(source);

        var animalTree = trees.FirstOrDefault(
            t => t.FilePath.EndsWith("Animal.g.cs", StringComparison.OrdinalIgnoreCase));

        Assert.NotNull(animalTree);
    }

    [Fact]
    public void AbstractBaseWithTwoConcreteSubtypes_EmitsStrategyUsingBothSubtypeProviders()
    {
        var source = """
            using Conjecture;

            namespace MyApp;

            [GenerateStrategy]
            public abstract partial class Animal { }

            [GenerateStrategy]
            public partial class Dog : Animal { }

            [GenerateStrategy]
            public partial class Cat : Animal { }
            """;

        var text = GetGeneratedText(source, "Animal.g.cs");

        Assert.Contains("DogStrategyProvider", text);
        Assert.Contains("CatStrategyProvider", text);
    }

    [Fact]
    public void ConcreteGenerateStrategyType_StillGeneratesViaExistingPipeline()
    {
        var source = """
            using Conjecture;

            namespace MyApp;

            [GenerateStrategy]
            public partial class Point { public Point(int X, int Y) { } }
            """;

        var text = GetGeneratedText(source, "Point.g.cs");

        Assert.Contains("new MyApp.Point(", text);
        Assert.Contains("ctx.Generate(", text);
    }

    [Fact]
    public void AbstractBaseWithNoConcreteSubtypes_EmitsCon302Diagnostic()
    {
        var source = """
            using Conjecture;

            namespace MyApp;

            [GenerateStrategy]
            public abstract partial class Animal { }
            """;

        var diagnostics = GetGeneratorDiagnostics(source);

        Assert.Contains(diagnostics, d => d.Id == "CON302");
    }

    [Fact]
    public void AbstractBaseWithOnlyAbstractSubtype_EmitsCon302Diagnostic()
    {
        var source = """
            using Conjecture;

            namespace MyApp;

            [GenerateStrategy]
            public abstract partial class Animal { }

            [GenerateStrategy]
            public abstract partial class Mammal : Animal { }
            """;

        var diagnostics = GetGeneratorDiagnostics(source);

        Assert.Contains(diagnostics, d => d.Id == "CON302");
    }

    [Fact]
    public void MultipleAbstractBases_GeneratesSeparateSourceFilesForEach()
    {
        var source = """
            using Conjecture;

            namespace MyApp;

            [GenerateStrategy]
            public abstract partial class Shape { }

            [GenerateStrategy]
            public partial class Circle : Shape { }

            [GenerateStrategy]
            public abstract partial class Color { }

            [GenerateStrategy]
            public partial class Red : Color { }
            """;

        (var trees, _, _) = RunGenerator(source);

        var shapeTree = trees.FirstOrDefault(
            t => t.FilePath.EndsWith("Shape.g.cs", StringComparison.OrdinalIgnoreCase));
        var colorTree = trees.FirstOrDefault(
            t => t.FilePath.EndsWith("Color.g.cs", StringComparison.OrdinalIgnoreCase));

        Assert.NotNull(shapeTree);
        Assert.NotNull(colorTree);
    }

    [Fact]
    public void ConcreteAndAbstractTypes_GeneratesBothConcretePipelineAndHierarchyPipeline()
    {
        var source = """
            using Conjecture;

            namespace MyApp;

            [GenerateStrategy]
            public partial class Point { public Point(int X, int Y) { } }

            [GenerateStrategy]
            public abstract partial class Animal { }

            [GenerateStrategy]
            public partial class Dog : Animal { }
            """;

        (var trees, _, _) = RunGenerator(source);

        var pointTree = trees.FirstOrDefault(
            t => t.FilePath.EndsWith("Point.g.cs", StringComparison.OrdinalIgnoreCase));
        var animalTree = trees.FirstOrDefault(
            t => t.FilePath.EndsWith("Animal.g.cs", StringComparison.OrdinalIgnoreCase));

        Assert.NotNull(pointTree);
        Assert.NotNull(animalTree);
    }

    private static string GetGeneratedText(string source, string fileName)
    {
        (var trees, _, _) = RunGenerator(source);
        var tree = trees.FirstOrDefault(
            t => t.FilePath.EndsWith(fileName, StringComparison.OrdinalIgnoreCase));
        Assert.NotNull(tree);
        return tree.GetText().ToString();
    }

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