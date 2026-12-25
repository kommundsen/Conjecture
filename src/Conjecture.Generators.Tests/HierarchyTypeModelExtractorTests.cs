// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Collections.Immutable;
using System.IO;
using System.Linq;

using Conjecture.Generators;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Conjecture.Generators.Tests;

public sealed class HierarchyTypeModelExtractorTests
{
    [Fact]
    public void Extract_AbstractClassWithTwoGenerateStrategyConcreteSubtypes_ReturnsModelWithBothSubtypes()
    {
        var baseSymbol = CompileAndGetSymbol(
            """
            using Conjecture;
            namespace MyApp;
            public abstract class Shape { }
            [GenerateStrategy] public partial class Circle : Shape { public Circle(int radius) { } }
            [GenerateStrategy] public partial class Rectangle : Shape { public Rectangle(int width, int height) { } }
            """,
            "MyApp.Shape");

        var circleSymbol = CompileAndGetSymbol(
            """
            using Conjecture;
            namespace MyApp;
            public abstract class Shape { }
            [GenerateStrategy] public partial class Circle : Shape { public Circle(int radius) { } }
            [GenerateStrategy] public partial class Rectangle : Shape { public Rectangle(int width, int height) { } }
            """,
            "MyApp.Circle");

        var rectangleSymbol = CompileAndGetSymbol(
            """
            using Conjecture;
            namespace MyApp;
            public abstract class Shape { }
            [GenerateStrategy] public partial class Circle : Shape { public Circle(int radius) { } }
            [GenerateStrategy] public partial class Rectangle : Shape { public Rectangle(int width, int height) { } }
            """,
            "MyApp.Rectangle");

        ImmutableArray<INamedTypeSymbol> markedSymbols = [circleSymbol, rectangleSymbol];
        (var model, var diagnostics) = HierarchyTypeModelExtractor.Extract(baseSymbol, markedSymbols);

        Assert.Empty(diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error));
        Assert.NotNull(model);
        Assert.Equal(2, model.Subtypes.Length);
        Assert.Equal("MyApp.Circle", model.Subtypes[0].FullyQualifiedName);
        Assert.Equal("MyApp.Rectangle", model.Subtypes[1].FullyQualifiedName);
    }

    [Fact]
    public void Extract_AbstractRecordWithGenerateStrategyConcreteSubtypes_ReturnsModelWithSubtypes()
    {
        var baseSymbol = CompileAndGetSymbol(
            """
            using Conjecture;
            namespace MyApp;
            public abstract record Figure;
            [GenerateStrategy] public sealed partial record Triangle(int Base, int Height) : Figure;
            [GenerateStrategy] public sealed partial record Diamond(int Diagonal1, int Diagonal2) : Figure;
            """,
            "MyApp.Figure");

        var triangleSymbol = CompileAndGetSymbol(
            """
            using Conjecture;
            namespace MyApp;
            public abstract record Figure;
            [GenerateStrategy] public sealed partial record Triangle(int Base, int Height) : Figure;
            [GenerateStrategy] public sealed partial record Diamond(int Diagonal1, int Diagonal2) : Figure;
            """,
            "MyApp.Triangle");

        var diamondSymbol = CompileAndGetSymbol(
            """
            using Conjecture;
            namespace MyApp;
            public abstract record Figure;
            [GenerateStrategy] public sealed partial record Triangle(int Base, int Height) : Figure;
            [GenerateStrategy] public sealed partial record Diamond(int Diagonal1, int Diagonal2) : Figure;
            """,
            "MyApp.Diamond");

        ImmutableArray<INamedTypeSymbol> markedSymbols = [triangleSymbol, diamondSymbol];
        (var model, var diagnostics) = HierarchyTypeModelExtractor.Extract(baseSymbol, markedSymbols);

        Assert.Empty(diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error));
        Assert.NotNull(model);
        Assert.Equal(2, model.Subtypes.Length);
    }

    [Fact]
    public void Extract_AbstractBaseWithZeroQualifyingSubtypes_ReturnsNullAndDiagnostic()
    {
        var baseSymbol = CompileAndGetSymbol(
            """
            namespace MyApp;
            public abstract class Widget { }
            """,
            "MyApp.Widget");

        ImmutableArray<INamedTypeSymbol> markedSymbols = [];
        (var model, var diagnostics) = HierarchyTypeModelExtractor.Extract(baseSymbol, markedSymbols);

        Assert.Null(model);
        Assert.NotEmpty(diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error));
    }

    [Fact]
    public void Extract_IntermediateAbstractSubtype_ExcludesIntermediateFromModel()
    {
        var baseSymbol = CompileAndGetSymbol(
            """
            using Conjecture;
            namespace MyApp;
            public abstract class Animal { }
            public abstract class Quadruped : Animal { }
            [GenerateStrategy] public partial class Dog : Quadruped { public Dog(string name) { } }
            """,
            "MyApp.Animal");

        var dogSymbol = CompileAndGetSymbol(
            """
            using Conjecture;
            namespace MyApp;
            public abstract class Animal { }
            public abstract class Quadruped : Animal { }
            [GenerateStrategy] public partial class Dog : Quadruped { public Dog(string name) { } }
            """,
            "MyApp.Dog");

        ImmutableArray<INamedTypeSymbol> markedSymbols = [dogSymbol];
        (var model, var diagnostics) = HierarchyTypeModelExtractor.Extract(baseSymbol, markedSymbols);

        Assert.Empty(diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error));
        Assert.NotNull(model);
        Assert.Single(model.Subtypes);
        Assert.Equal("MyApp.Dog", model.Subtypes[0].FullyQualifiedName);
    }

    [Fact]
    public void Extract_GenericAbstractBaseWithGenericConcreteSubtype_ThreadsTypeParametersThroughModel()
    {
        var baseSymbol = CompileAndGetSymbol(
            """
            using Conjecture;
            namespace MyApp;
            public abstract class Container<T> { }
            [GenerateStrategy] public partial class Box<T> : Container<T> { public Box(T value) { } }
            """,
            "MyApp.Container`1");

        var boxSymbol = CompileAndGetSymbol(
            """
            using Conjecture;
            namespace MyApp;
            public abstract class Container<T> { }
            [GenerateStrategy] public partial class Box<T> : Container<T> { public Box(T value) { } }
            """,
            "MyApp.Box`1");

        ImmutableArray<INamedTypeSymbol> markedSymbols = [boxSymbol];
        (var model, var diagnostics) = HierarchyTypeModelExtractor.Extract(baseSymbol, markedSymbols);

        Assert.Empty(diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error));
        Assert.NotNull(model);
        Assert.Single(model.TypeParameters);
        Assert.Equal("T", model.TypeParameters[0]);
        Assert.Single(model.Subtypes);
    }

    [Fact]
    public void Extract_PopulatesHierarchyTypeModelFields()
    {
        var baseSymbol = CompileAndGetSymbol(
            """
            using Conjecture;
            namespace MyApp;
            public abstract class Shape { }
            [GenerateStrategy] public partial class Circle : Shape { public Circle(int radius) { } }
            """,
            "MyApp.Shape");

        var circleSymbol = CompileAndGetSymbol(
            """
            using Conjecture;
            namespace MyApp;
            public abstract class Shape { }
            [GenerateStrategy] public partial class Circle : Shape { public Circle(int radius) { } }
            """,
            "MyApp.Circle");

        ImmutableArray<INamedTypeSymbol> markedSymbols = [circleSymbol];
        (var model, _) = HierarchyTypeModelExtractor.Extract(baseSymbol, markedSymbols);

        Assert.NotNull(model);
        Assert.Equal("MyApp.Shape", model.FullyQualifiedName);
        Assert.Equal("MyApp", model.Namespace);
        Assert.Equal("Shape", model.TypeName);
    }

    [Fact]
    public void Extract_SubtypeModelPopulatesProviderTypeName()
    {
        var baseSymbol = CompileAndGetSymbol(
            """
            using Conjecture;
            namespace MyApp;
            public abstract class Shape { }
            [GenerateStrategy] public partial class Circle : Shape { public Circle(int radius) { } }
            """,
            "MyApp.Shape");

        var circleSymbol = CompileAndGetSymbol(
            """
            using Conjecture;
            namespace MyApp;
            public abstract class Shape { }
            [GenerateStrategy] public partial class Circle : Shape { public Circle(int radius) { } }
            """,
            "MyApp.Circle");

        ImmutableArray<INamedTypeSymbol> markedSymbols = [circleSymbol];
        (var model, _) = HierarchyTypeModelExtractor.Extract(baseSymbol, markedSymbols);

        Assert.NotNull(model);
        Assert.NotEmpty(model.Subtypes);
        var providerTypeName = model.Subtypes[0].ProviderTypeName;
        Assert.NotEmpty(providerTypeName);
        Assert.EndsWith("StrategyProvider", providerTypeName);
    }

    [Fact]
    public void Extract_ConcreteSubtypeWithoutGenerateStrategyAttribute_EmitsCon205()
    {
        var baseSymbol = CompileAndGetSymbol(
            """
            namespace MyApp;
            public abstract class Shape { }
            public partial class Circle : Shape { public Circle(int radius) { } }
            """,
            "MyApp.Shape");

        var circleSymbol = CompileAndGetSymbol(
            """
            namespace MyApp;
            public abstract class Shape { }
            public partial class Circle : Shape { public Circle(int radius) { } }
            """,
            "MyApp.Circle");

        ImmutableArray<INamedTypeSymbol> markedSymbols = [circleSymbol];
        (var model, var diagnostics) = HierarchyTypeModelExtractor.Extract(baseSymbol, markedSymbols);

        Assert.Null(model);
        Assert.Single(diagnostics.Where(d => d.Id == "CON302"));
        var con205 = Assert.Single(diagnostics.Where(d => d.Id == "CON205"));
        Assert.Contains("Circle", con205.GetMessage());
        Assert.Contains("Shape", con205.GetMessage());
    }

    [Fact]
    public void Extract_ConcreteSubtypeWithGenerateStrategyAttribute_DoesNotEmitCon205()
    {
        var baseSymbol = CompileAndGetSymbol(
            """
            using Conjecture;
            namespace MyApp;
            public abstract class Shape { }
            [GenerateStrategy] public partial class Circle : Shape { public Circle(int radius) { } }
            """,
            "MyApp.Shape");

        var circleSymbol = CompileAndGetSymbol(
            """
            using Conjecture;
            namespace MyApp;
            public abstract class Shape { }
            [GenerateStrategy] public partial class Circle : Shape { public Circle(int radius) { } }
            """,
            "MyApp.Circle");

        ImmutableArray<INamedTypeSymbol> markedSymbols = [circleSymbol];
        (var model, var diagnostics) = HierarchyTypeModelExtractor.Extract(baseSymbol, markedSymbols);

        Assert.Empty(diagnostics.Where(d => d.Id == "CON205"));
    }

    [Fact]
    public void Extract_TwoNonDecoratedConcreteSubtypes_EmitsTwoCon205Diagnostics()
    {
        var baseSymbol = CompileAndGetSymbol(
            """
            namespace MyApp;
            public abstract class Shape { }
            public partial class Circle : Shape { public Circle(int radius) { } }
            public partial class Rectangle : Shape { public Rectangle(int width, int height) { } }
            """,
            "MyApp.Shape");

        var circleSymbol = CompileAndGetSymbol(
            """
            namespace MyApp;
            public abstract class Shape { }
            public partial class Circle : Shape { public Circle(int radius) { } }
            public partial class Rectangle : Shape { public Rectangle(int width, int height) { } }
            """,
            "MyApp.Circle");

        var rectangleSymbol = CompileAndGetSymbol(
            """
            namespace MyApp;
            public abstract class Shape { }
            public partial class Circle : Shape { public Circle(int radius) { } }
            public partial class Rectangle : Shape { public Rectangle(int width, int height) { } }
            """,
            "MyApp.Rectangle");

        ImmutableArray<INamedTypeSymbol> markedSymbols = [circleSymbol, rectangleSymbol];
        (var model, var diagnostics) = HierarchyTypeModelExtractor.Extract(baseSymbol, markedSymbols);

        Assert.Null(model);
        Assert.Single(diagnostics.Where(d => d.Id == "CON302"));
        var con205Diagnostics = diagnostics.Where(d => d.Id == "CON205").ToImmutableArray();
        Assert.Equal(2, con205Diagnostics.Length);
    }

    [Fact]
    public void Extract_WithCompilation_SubtypeInBothGenerateStrategySymbolsAndCompilation_EmitsExactlyOneCon205()
    {
        const string source = """
            using Conjecture;
            namespace MyApp;
            [GenerateStrategy] public abstract partial class Shape { }
            public partial class Circle : Shape { public Circle(int radius) { } }
            """;

        (var baseSymbol, var compilation) = CompileAndGetSymbolWithCompilation(source, "MyApp.Shape");
        var circleSymbol = compilation.GetTypeByMetadataName("MyApp.Circle")!;

        ImmutableArray<INamedTypeSymbol> markedSymbols = [circleSymbol];
        (var model, var diagnostics) = HierarchyTypeModelExtractor.Extract(baseSymbol, markedSymbols, compilation);

        Assert.Single(diagnostics.Where(d => d.Id == "CON205"));
    }

    [Fact]
    public void Extract_WithCompilation_EmitsCon205ForSubtypeAbsentFromGenerateStrategySymbols()
    {
        const string source = """
            using Conjecture;
            namespace MyApp;
            [GenerateStrategy] public abstract partial class Shape { }
            [GenerateStrategy] public partial class Circle : Shape { public Circle(int radius) { } }
            public partial class Square : Shape { public Square(int side) { } }
            """;

        (var baseSymbol, var compilation) = CompileAndGetSymbolWithCompilation(source, "MyApp.Shape");
        var circleSymbol = compilation.GetTypeByMetadataName("MyApp.Circle")!;

        ImmutableArray<INamedTypeSymbol> markedSymbols = [circleSymbol];
        (var model, var diagnostics) = HierarchyTypeModelExtractor.Extract(baseSymbol, markedSymbols, compilation);

        var con205 = Assert.Single(diagnostics.Where(d => d.Id == "CON205"));
        Assert.Contains("Square", con205.GetMessage());
        Assert.Contains("Shape", con205.GetMessage());
    }

    private static INamedTypeSymbol CompileAndGetSymbol(string source, string metadataName)
    {
        (var symbol, _) = CompileAndGetSymbolWithCompilation(source, metadataName);
        return symbol;
    }

    private static (INamedTypeSymbol Symbol, CSharpCompilation Compilation) CompileAndGetSymbolWithCompilation(string source, string metadataName)
    {
        var runtimeDir = Path.GetDirectoryName(typeof(object).Assembly.Location)!;
        var compilation = CSharpCompilation.Create(
            assemblyName: "TestAssembly",
            syntaxTrees: [CSharpSyntaxTree.ParseText(source)],
            references:
            [
                MetadataReference.CreateFromFile(typeof(object).Assembly.Location),
                MetadataReference.CreateFromFile(Path.Combine(runtimeDir, "System.Runtime.dll")),
                MetadataReference.CreateFromFile(typeof(Conjecture.GenerateStrategyAttribute).Assembly.Location),
            ],
            options: new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));

        var symbol = compilation.GetTypeByMetadataName(metadataName);
        Assert.NotNull(symbol);
        return (symbol, compilation);
    }
}