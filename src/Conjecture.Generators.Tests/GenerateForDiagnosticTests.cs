// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Collections.Immutable;
using System.IO;
using System.Linq;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Conjecture.Generators.Tests;

public sealed class GenerateForDiagnosticTests
{
    // --- CON310: Strategy.For<T>() where T is an interface ---

    [Fact]
    public void InterfaceTypeArgument_EmitsCon310()
    {
        var source = """
            using Conjecture;
            namespace MyApp;
            public interface IShape { }
            public class Usage
            {
                public void Run() { Strategy.For<IShape>(); }
            }
            """;

        var diagnostics = GetGeneratorDiagnostics(source);

        Assert.Contains(diagnostics, d => d.Id == DiagnosticDescriptors.Con310.Id);
    }

    [Fact]
    public void InterfaceTypeArgument_Con310IsError()
    {
        var source = """
            using Conjecture;
            namespace MyApp;
            public interface IShape { }
            public class Usage
            {
                public void Run() { Strategy.For<IShape>(); }
            }
            """;

        var diagnostics = GetGeneratorDiagnostics(source);
        var con310 = diagnostics.FirstOrDefault(d => d.Id == DiagnosticDescriptors.Con310.Id);

        Assert.NotNull(con310);
        Assert.Equal(DiagnosticSeverity.Error, con310.Severity);
    }

    [Fact]
    public void InterfaceTypeArgument_NoCodeGenerated()
    {
        var source = """
            using Conjecture;
            namespace MyApp;
            public interface IShape { }
            public class Usage
            {
                public void Run() { Strategy.For<IShape>(); }
            }
            """;

        (var trees, _, _) = RunGenerator(source);

        var hasRegistry = trees.Any(
            t => t.FilePath.EndsWith("StrategyRegistration.g.cs", StringComparison.OrdinalIgnoreCase));
        Assert.False(hasRegistry);
    }

    [Fact]
    public void InterfaceTypeArgument_DiagnosticPointsToCallSite()
    {
        var source = """
            using Conjecture;
            namespace MyApp;
            public interface IShape { }
            public class Usage
            {
                public void Run() { Strategy.For<IShape>(); }
            }
            """;

        var diagnostics = GetGeneratorDiagnostics(source);
        var con310 = diagnostics.FirstOrDefault(d => d.Id == DiagnosticDescriptors.Con310.Id);

        Assert.NotNull(con310);
        Assert.NotEqual(Location.None, con310.Location);
    }

    // --- CON311: Strategy.For<T>() where T is abstract with no [GenerateStrategy] concrete subtypes ---

    [Fact]
    public void AbstractTypeWithNoGenerateStrategySubtypes_EmitsCon311()
    {
        var source = """
            using Conjecture;
            namespace MyApp;
            public abstract class AbstractBase { }
            public class ConcreteChild : AbstractBase { }
            public class Usage
            {
                public void Run() { Strategy.For<AbstractBase>(); }
            }
            """;

        var diagnostics = GetGeneratorDiagnostics(source);

        Assert.Contains(diagnostics, d => d.Id == DiagnosticDescriptors.Con311.Id);
    }

    [Fact]
    public void AbstractTypeWithNoGenerateStrategySubtypes_Con311IsError()
    {
        var source = """
            using Conjecture;
            namespace MyApp;
            public abstract class AbstractBase { }
            public class ConcreteChild : AbstractBase { }
            public class Usage
            {
                public void Run() { Strategy.For<AbstractBase>(); }
            }
            """;

        var diagnostics = GetGeneratorDiagnostics(source);
        var con311 = diagnostics.FirstOrDefault(d => d.Id == DiagnosticDescriptors.Con311.Id);

        Assert.NotNull(con311);
        Assert.Equal(DiagnosticSeverity.Error, con311.Severity);
    }

    [Fact]
    public void AbstractTypeWithNoGenerateStrategySubtypes_DiagnosticPointsToCallSite()
    {
        var source = """
            using Conjecture;
            namespace MyApp;
            public abstract class AbstractBase { }
            public class ConcreteChild : AbstractBase { }
            public class Usage
            {
                public void Run() { Strategy.For<AbstractBase>(); }
            }
            """;

        var diagnostics = GetGeneratorDiagnostics(source);
        var con311 = diagnostics.FirstOrDefault(d => d.Id == DiagnosticDescriptors.Con311.Id);

        Assert.NotNull(con311);
        Assert.NotEqual(Location.None, con311.Location);
    }

    // --- CON312: Strategy.For<T>() where T has no registered IStrategyProvider<T> ---

    [Fact]
    public void ConcreteTypeWithNoGenerateStrategyAndNoProvider_EmitsCon312()
    {
        var source = """
            using Conjecture;
            namespace MyApp;
            public class Order { public int Id { get; set; } }
            public class Usage
            {
                public void Run() { Strategy.For<Order>(); }
            }
            """;

        var diagnostics = GetGeneratorDiagnostics(source);

        Assert.Contains(diagnostics, d => d.Id == DiagnosticDescriptors.Con312.Id);
    }

    [Fact]
    public void ConcreteTypeWithNoGenerateStrategyAndNoProvider_Con312IsError()
    {
        var source = """
            using Conjecture;
            namespace MyApp;
            public class Order { public int Id { get; set; } }
            public class Usage
            {
                public void Run() { Strategy.For<Order>(); }
            }
            """;

        var diagnostics = GetGeneratorDiagnostics(source);
        var con312 = diagnostics.FirstOrDefault(d => d.Id == DiagnosticDescriptors.Con312.Id);

        Assert.NotNull(con312);
        Assert.Equal(DiagnosticSeverity.Error, con312.Severity);
    }

    [Fact]
    public void ConcreteTypeWithNoGenerateStrategyAndNoProvider_DiagnosticPointsToCallSite()
    {
        var source = """
            using Conjecture;
            namespace MyApp;
            public class Order { public int Id { get; set; } }
            public class Usage
            {
                public void Run() { Strategy.For<Order>(); }
            }
            """;

        var diagnostics = GetGeneratorDiagnostics(source);
        var con312 = diagnostics.FirstOrDefault(d => d.Id == DiagnosticDescriptors.Con312.Id);

        Assert.NotNull(con312);
        Assert.NotEqual(Location.None, con312.Location);
    }

    // --- No diagnostic: Strategy.For<T>() where T has [GenerateStrategy] ---

    [Fact]
    public void GenerateStrategyDecoratedType_ProducesNoCon310Con311Con312()
    {
        var source = """
            using Conjecture;
            namespace MyApp;
            [GenerateStrategy] public partial record Order(int Id, string Name);
            public class Usage
            {
                public void Run() { Strategy.For<Order>(); }
            }
            """;

        var diagnostics = GetGeneratorDiagnostics(source);

        Assert.DoesNotContain(diagnostics, d => d.Id == DiagnosticDescriptors.Con310.Id);
        Assert.DoesNotContain(diagnostics, d => d.Id == DiagnosticDescriptors.Con311.Id);
        Assert.DoesNotContain(diagnostics, d => d.Id == DiagnosticDescriptors.Con312.Id);
    }

    [Fact]
    public void GenerateStrategyDecoratedType_RegistryEntryEmitted()
    {
        var source = """
            using Conjecture;
            namespace MyApp;
            [GenerateStrategy] public partial record Order(int Id, string Name);
            public class Usage
            {
                public void Run() { Strategy.For<Order>(); }
            }
            """;

        (var trees, _, _) = RunGenerator(source);

        var hasRegistry = trees.Any(
            t => t.FilePath.EndsWith("StrategyRegistration.g.cs", StringComparison.OrdinalIgnoreCase));
        Assert.True(hasRegistry);
    }

    // --- CON311: nested [GenerateStrategy] subtype should suppress CON311 ---

    [Fact]
    public void AbstractTypeWithNestedGenerateStrategySubtype_NoCon311()
    {
        var source = """
            using Conjecture;
            using System.Threading;

            namespace Tests;

            public abstract class Shape { }

            public class ShapeContainer
            {
                [GenerateStrategy]
                public partial class Circle : Shape
                {
                    public double Radius { get; init; }
                }
            }

            public class Usage
            {
                public void Use() => _ = Strategy.For<Shape>();
            }
            """;

        var diagnostics = GetGeneratorDiagnostics(source);
        var con311 = diagnostics.FirstOrDefault(d => d.Id == DiagnosticDescriptors.Con311.Id);

        Assert.Null(con311);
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

        GeneratorDriver driver = CSharpGeneratorDriver.Create(new GenerateForGenerator());
        var result = driver.RunGenerators(inputCompilation).GetRunResult();

        Compilation outputCompilation = inputCompilation.AddSyntaxTrees(result.GeneratedTrees);
        return (result.GeneratedTrees, outputCompilation, result.Diagnostics);
    }
}