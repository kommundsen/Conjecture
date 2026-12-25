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
    public void Extract_AbstractClassWithTwoArbitraryConcreteSubtypes_ReturnsModelWithBothSubtypes()
    {
        var baseSymbol = CompileAndGetSymbol(
            """
            using Conjecture.Core;
            namespace MyApp;
            public abstract class Shape { }
            [Arbitrary] public partial class Circle : Shape { public Circle(int radius) { } }
            [Arbitrary] public partial class Rectangle : Shape { public Rectangle(int width, int height) { } }
            """,
            "MyApp.Shape");

        var circleSymbol = CompileAndGetSymbol(
            """
            using Conjecture.Core;
            namespace MyApp;
            public abstract class Shape { }
            [Arbitrary] public partial class Circle : Shape { public Circle(int radius) { } }
            [Arbitrary] public partial class Rectangle : Shape { public Rectangle(int width, int height) { } }
            """,
            "MyApp.Circle");

        var rectangleSymbol = CompileAndGetSymbol(
            """
            using Conjecture.Core;
            namespace MyApp;
            public abstract class Shape { }
            [Arbitrary] public partial class Circle : Shape { public Circle(int radius) { } }
            [Arbitrary] public partial class Rectangle : Shape { public Rectangle(int width, int height) { } }
            """,
            "MyApp.Rectangle");

        ImmutableArray<INamedTypeSymbol> arbitrarySymbols = [circleSymbol, rectangleSymbol];
        (var model, var diagnostics) = HierarchyTypeModelExtractor.Extract(baseSymbol, arbitrarySymbols);

        Assert.Empty(diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error));
        Assert.NotNull(model);
        Assert.Equal(2, model.Subtypes.Length);
        Assert.Equal("MyApp.Circle", model.Subtypes[0].FullyQualifiedName);
        Assert.Equal("MyApp.Rectangle", model.Subtypes[1].FullyQualifiedName);
    }

    [Fact]
    public void Extract_AbstractRecordWithArbitraryConcreteSubtypes_ReturnsModelWithSubtypes()
    {
        var baseSymbol = CompileAndGetSymbol(
            """
            using Conjecture.Core;
            namespace MyApp;
            public abstract record Figure;
            [Arbitrary] public sealed partial record Triangle(int Base, int Height) : Figure;
            [Arbitrary] public sealed partial record Diamond(int Diagonal1, int Diagonal2) : Figure;
            """,
            "MyApp.Figure");

        var triangleSymbol = CompileAndGetSymbol(
            """
            using Conjecture.Core;
            namespace MyApp;
            public abstract record Figure;
            [Arbitrary] public sealed partial record Triangle(int Base, int Height) : Figure;
            [Arbitrary] public sealed partial record Diamond(int Diagonal1, int Diagonal2) : Figure;
            """,
            "MyApp.Triangle");

        var diamondSymbol = CompileAndGetSymbol(
            """
            using Conjecture.Core;
            namespace MyApp;
            public abstract record Figure;
            [Arbitrary] public sealed partial record Triangle(int Base, int Height) : Figure;
            [Arbitrary] public sealed partial record Diamond(int Diagonal1, int Diagonal2) : Figure;
            """,
            "MyApp.Diamond");

        ImmutableArray<INamedTypeSymbol> arbitrarySymbols = [triangleSymbol, diamondSymbol];
        (var model, var diagnostics) = HierarchyTypeModelExtractor.Extract(baseSymbol, arbitrarySymbols);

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

        ImmutableArray<INamedTypeSymbol> arbitrarySymbols = [];
        (var model, var diagnostics) = HierarchyTypeModelExtractor.Extract(baseSymbol, arbitrarySymbols);

        Assert.Null(model);
        Assert.NotEmpty(diagnostics.Where(d => d.Severity == DiagnosticSeverity.Error));
    }

    [Fact]
    public void Extract_IntermediateAbstractSubtype_ExcludesIntermediateFromModel()
    {
        var baseSymbol = CompileAndGetSymbol(
            """
            using Conjecture.Core;
            namespace MyApp;
            public abstract class Animal { }
            public abstract class Quadruped : Animal { }
            [Arbitrary] public partial class Dog : Quadruped { public Dog(string name) { } }
            """,
            "MyApp.Animal");

        var dogSymbol = CompileAndGetSymbol(
            """
            using Conjecture.Core;
            namespace MyApp;
            public abstract class Animal { }
            public abstract class Quadruped : Animal { }
            [Arbitrary] public partial class Dog : Quadruped { public Dog(string name) { } }
            """,
            "MyApp.Dog");

        ImmutableArray<INamedTypeSymbol> arbitrarySymbols = [dogSymbol];
        (var model, var diagnostics) = HierarchyTypeModelExtractor.Extract(baseSymbol, arbitrarySymbols);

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
            using Conjecture.Core;
            namespace MyApp;
            public abstract class Container<T> { }
            [Arbitrary] public partial class Box<T> : Container<T> { public Box(T value) { } }
            """,
            "MyApp.Container`1");

        var boxSymbol = CompileAndGetSymbol(
            """
            using Conjecture.Core;
            namespace MyApp;
            public abstract class Container<T> { }
            [Arbitrary] public partial class Box<T> : Container<T> { public Box(T value) { } }
            """,
            "MyApp.Box`1");

        ImmutableArray<INamedTypeSymbol> arbitrarySymbols = [boxSymbol];
        (var model, var diagnostics) = HierarchyTypeModelExtractor.Extract(baseSymbol, arbitrarySymbols);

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
            using Conjecture.Core;
            namespace MyApp;
            public abstract class Shape { }
            [Arbitrary] public partial class Circle : Shape { public Circle(int radius) { } }
            """,
            "MyApp.Shape");

        var circleSymbol = CompileAndGetSymbol(
            """
            using Conjecture.Core;
            namespace MyApp;
            public abstract class Shape { }
            [Arbitrary] public partial class Circle : Shape { public Circle(int radius) { } }
            """,
            "MyApp.Circle");

        ImmutableArray<INamedTypeSymbol> arbitrarySymbols = [circleSymbol];
        (var model, _) = HierarchyTypeModelExtractor.Extract(baseSymbol, arbitrarySymbols);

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
            using Conjecture.Core;
            namespace MyApp;
            public abstract class Shape { }
            [Arbitrary] public partial class Circle : Shape { public Circle(int radius) { } }
            """,
            "MyApp.Shape");

        var circleSymbol = CompileAndGetSymbol(
            """
            using Conjecture.Core;
            namespace MyApp;
            public abstract class Shape { }
            [Arbitrary] public partial class Circle : Shape { public Circle(int radius) { } }
            """,
            "MyApp.Circle");

        ImmutableArray<INamedTypeSymbol> arbitrarySymbols = [circleSymbol];
        (var model, _) = HierarchyTypeModelExtractor.Extract(baseSymbol, arbitrarySymbols);

        Assert.NotNull(model);
        Assert.NotEmpty(model.Subtypes);
        var providerTypeName = model.Subtypes[0].ProviderTypeName;
        Assert.NotEmpty(providerTypeName);
        Assert.EndsWith("Arbitrary", providerTypeName);
    }

    [Fact]
    public void Extract_ConcreteSubtypeWithoutArbitraryAttribute_EmitsCon205()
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

        ImmutableArray<INamedTypeSymbol> arbitrarySymbols = [circleSymbol];
        (var model, var diagnostics) = HierarchyTypeModelExtractor.Extract(baseSymbol, arbitrarySymbols);

        Assert.Null(model);
        Assert.Single(diagnostics.Where(d => d.Id == "CON302"));
        var con205 = Assert.Single(diagnostics.Where(d => d.Id == "CON205"));
        Assert.Contains("Circle", con205.GetMessage());
        Assert.Contains("Shape", con205.GetMessage());
    }

    [Fact]
    public void Extract_ConcreteSubtypeWithArbitraryAttribute_DoesNotEmitCon205()
    {
        var baseSymbol = CompileAndGetSymbol(
            """
            using Conjecture.Core;
            namespace MyApp;
            public abstract class Shape { }
            [Arbitrary] public partial class Circle : Shape { public Circle(int radius) { } }
            """,
            "MyApp.Shape");

        var circleSymbol = CompileAndGetSymbol(
            """
            using Conjecture.Core;
            namespace MyApp;
            public abstract class Shape { }
            [Arbitrary] public partial class Circle : Shape { public Circle(int radius) { } }
            """,
            "MyApp.Circle");

        ImmutableArray<INamedTypeSymbol> arbitrarySymbols = [circleSymbol];
        (var model, var diagnostics) = HierarchyTypeModelExtractor.Extract(baseSymbol, arbitrarySymbols);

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

        ImmutableArray<INamedTypeSymbol> arbitrarySymbols = [circleSymbol, rectangleSymbol];
        (var model, var diagnostics) = HierarchyTypeModelExtractor.Extract(baseSymbol, arbitrarySymbols);

        Assert.Null(model);
        Assert.Single(diagnostics.Where(d => d.Id == "CON302"));
        var con205Diagnostics = diagnostics.Where(d => d.Id == "CON205").ToImmutableArray();
        Assert.Equal(2, con205Diagnostics.Length);
    }

    [Fact]
    public void Extract_WithCompilation_SubtypeInBothArbitrarySymbolsAndCompilation_EmitsExactlyOneCon205()
    {
        const string source = """
            using Conjecture.Core;
            namespace MyApp;
            [Arbitrary] public abstract partial class Shape { }
            public partial class Circle : Shape { public Circle(int radius) { } }
            """;

        (var baseSymbol, var compilation) = CompileAndGetSymbolWithCompilation(source, "MyApp.Shape");
        var circleSymbol = compilation.GetTypeByMetadataName("MyApp.Circle")!;

        ImmutableArray<INamedTypeSymbol> arbitrarySymbols = [circleSymbol];
        (var model, var diagnostics) = HierarchyTypeModelExtractor.Extract(baseSymbol, arbitrarySymbols, compilation);

        Assert.Single(diagnostics.Where(d => d.Id == "CON205"));
    }

    [Fact]
    public void Extract_WithCompilation_EmitsCon205ForSubtypeAbsentFromArbitrarySymbols()
    {
        const string source = """
            using Conjecture.Core;
            namespace MyApp;
            [Arbitrary] public abstract partial class Shape { }
            [Arbitrary] public partial class Circle : Shape { public Circle(int radius) { } }
            public partial class Square : Shape { public Square(int side) { } }
            """;

        (var baseSymbol, var compilation) = CompileAndGetSymbolWithCompilation(source, "MyApp.Shape");
        var circleSymbol = compilation.GetTypeByMetadataName("MyApp.Circle")!;

        ImmutableArray<INamedTypeSymbol> arbitrarySymbols = [circleSymbol];
        (var model, var diagnostics) = HierarchyTypeModelExtractor.Extract(baseSymbol, arbitrarySymbols, compilation);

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
                MetadataReference.CreateFromFile(typeof(Conjecture.Core.ArbitraryAttribute).Assembly.Location),
            ],
            options: new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));

        var symbol = compilation.GetTypeByMetadataName(metadataName);
        Assert.NotNull(symbol);
        return (symbol, compilation);
    }
}