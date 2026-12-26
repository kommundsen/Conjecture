// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Collections.Immutable;
using System.Reflection;
using System.Runtime.CompilerServices;

using Conjecture.Internal;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Conjecture.Generators.Tests;

/// <summary>Runs all generators together, as in a real project, and compiles and runs what they write.</summary>
public sealed class GeneratedCodeTests
{
    private const string Preamble = """
        using System;
        using System.Collections.Generic;
        using System.Collections.Immutable;
        using Conjecture;
        namespace System.Runtime.CompilerServices { class UnionAttribute : Attribute; }
        namespace MyApp;

        """;

    private const string Inner = "[GenerateStrategy] public partial record Inner(int X);";

    // What the compiler makes of `union Shape(int, Inner)`.
    private const string Union = Inner + """
        [System.Runtime.CompilerServices.Union] public struct Shape
        {
            public Shape(int value) { Value = value; }
            public Shape(Inner value) { Value = value; }
            public object Value { get; }
        }
        """;

    [Theory]
    [InlineData("int?")]
    [InlineData("nint")]
    [InlineData("int[]")]
    [InlineData("Half")]
    [InlineData("Uri")]
    [InlineData("List<int>")]
    [InlineData("IList<string>")]
    [InlineData("IEnumerable<int>")]
    [InlineData("HashSet<int>")]
    [InlineData("IReadOnlySet<int>")]
    [InlineData("Dictionary<string, int>")]
    [InlineData("IReadOnlyDictionary<string, int>")]
    [InlineData("ImmutableArray<int>")]
    [InlineData("(int, string)")]
    [InlineData("(int, int, int, int, int)")]
    [InlineData("List<List<DayOfWeek>>")]
    [InlineData("List<Inner>")]
    [InlineData("Dictionary<string, (Inner, Guid)>")]
    [InlineData("Shape")]
    [InlineData("List<Shape>")]
    public void MemberType_Supported_GeneratesValues(string type)
    {
        Assert.NotNull(Generate(Union + $"[GenerateStrategy] public partial record Outer({type} Member);", "Outer"));
        Assert.NotNull(Generate(Union + $"[GenerateStrategy] public partial class Outer {{ public {type} Member {{ get; init; }} }}", "Outer"));
    }

    [Fact]
    public void Union_WithGenerateStrategy_GeneratesValues()
    {
        Assert.NotNull(Generate(Union.Replace("[System.Runtime", "[GenerateStrategy, System.Runtime"), "Shape"));
    }

    [Theory]
    [InlineData("[GenerateStrategy] public partial record Sum(Expression Left, Expression Right);")]
    [InlineData("[GenerateStrategy] public partial class Sum { public List<Expression> Terms { get; init; } = []; }")]
    [InlineData("""
        [GenerateStrategy] public abstract partial record Sum;
        [GenerateStrategy] public partial record Plus(Expression Left, Expression Right) : Sum;
        """)]
    public void Union_ContainsItself_GeneratesValues(string sum)
    {
        Assert.NotNull(Generate(sum + """
            [System.Runtime.CompilerServices.Union] public struct Expression
            {
                public Expression(int value) { Value = value; }
                public Expression(Sum value) { Value = value; }
                public object Value { get; }
            }
            """, "Expression"));
    }

    [Fact]
    public void Record_ContainsItself_GeneratesValues()
    {
        Assert.NotNull(Generate("[GenerateStrategy] public partial record Tree(int X, Tree? Left);", "Tree"));
        Assert.NotNull(Generate("[GenerateStrategy] public partial class Tree { public int X { get; init; } public Tree? Left { get; init; } }", "Tree"));
    }

    [Theory]
    [InlineData("[GenerateStrategy] public partial record Outer(TimeProvider Member);")]
    [InlineData("[GenerateStrategy] public partial record Outer(List<TimeProvider> Member);")]
    [InlineData("[GenerateStrategy] public partial record Outer(List<Outer> Member);")]
    [InlineData("[GenerateStrategy] public partial record Outer(List<Other> Member); [GenerateStrategy] public partial record Other(Outer O);")]
    [InlineData("[GenerateStrategy] public partial record Outer(Other Member); [GenerateStrategy] public partial record Other(TimeProvider P);")]
    [InlineData("[GenerateStrategy] public partial record Outer(List<Other> Member); [GenerateStrategy] public partial record Other(TimeProvider P);")]
    [InlineData("[GenerateStrategy] public abstract partial class Outer; public partial class Sub(TimeProvider p) : Outer; [GenerateStrategy] public partial class Sub2(int p) : Outer;")]
    public void MemberType_Unsupported_OnlyWarns(string source)
    {
        var (_, diagnostics) = Compile(source);

        Assert.DoesNotContain(diagnostics, d => d.Severity == DiagnosticSeverity.Error);
        Assert.Contains(diagnostics, d => d.Id is "CON202" or "CON205");
    }

    [Theory]
    [InlineData("int")]
    [InlineData("int[]")]
    [InlineData("IReadOnlyList<Inner>")]
    [InlineData("(Guid, decimal)")]
    [InlineData("Shape")]
    public void StrategyFor_SupportedType_NoDiagnostic(string type)
    {
        var (_, diagnostics) = Compile(Union + $$"""class Tests { Strategy<{{type}}> S() => Strategy.For<{{type}}>(); }""");

        Assert.DoesNotContain(diagnostics, d => d.Severity >= DiagnosticSeverity.Warning);
    }

    [Theory]
    [InlineData("TimeProvider", "CON311")]
    [InlineData("IComparable", "CON310")]
    [InlineData("Random", "CON312")]
    [InlineData("Random[]", "CON312")]
    [InlineData("List<Random>", "CON312")]
    public void StrategyFor_UnsupportedType_Reports(string type, string id)
    {
        var (_, diagnostics) = Compile($$"""class Tests { Strategy<{{type}}> S() => Strategy.For<{{type}}>(); }""");

        Assert.Single(diagnostics, d => d.Id == id);
    }

    [Fact]
    public void StrategyFor_TypeParameter_NoDiagnostic()
    {
        var (_, diagnostics) = Compile("class Tests { Strategy<T> S<T>() => Strategy.For<T>(); }");

        Assert.DoesNotContain(diagnostics, d => d.Severity >= DiagnosticSeverity.Warning);
    }

    private static object? Generate(string source, string typeName)
    {
        var (compilation, diagnostics) = Compile(source);
        Assert.DoesNotContain(diagnostics, d => d.Severity >= DiagnosticSeverity.Warning && d.Id != "CS8618");

        using MemoryStream stream = new();
        Assert.True(compilation.Emit(stream).Success);
        var assembly = Assembly.Load(stream.ToArray());
        RuntimeHelpers.RunModuleConstructor(assembly.ManifestModule.ModuleHandle);
        var strategy = TypeStrategies.For(assembly.GetType("MyApp." + typeName, throwOnError: true)!);
        SplittableRandom random = new(1UL);
        return Enumerable.Range(0, 200).Select(_ => strategy.GenerateBoxed(ConjectureData.ForGeneration(random.Split()))).Last();
    }

    private static (Compilation Compilation, ImmutableArray<Diagnostic> Diagnostics) Compile(string source)
    {
        var references = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!)
            .Split(Path.PathSeparator)
            .Where(path => Path.GetFileName(path) is var file && (file.StartsWith("System.") || file == "Conjecture.Core.dll"))
            .Select(path => MetadataReference.CreateFromFile(path));
        // A name of its own, because the provider search goes through every loaded assembly.
        var compilation = CSharpCompilation.Create(
            "Generated" + Guid.NewGuid().ToString("N"),
            [CSharpSyntaxTree.ParseText(Preamble.Replace("namespace MyApp;", "namespace MyApp {") + source + "}")],
            references,
            // CS0436: .NET 11 has a UnionAttribute of its own.
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable)
                .WithSpecificDiagnosticOptions([new("CS0436", ReportDiagnostic.Suppress)]));

        CSharpGeneratorDriver
            .Create(new StrategyProviderGenerator(), new GenerateForGenerator(), new PropertyStrategyRegistryGenerator())
            .RunGeneratorsAndUpdateCompilation(compilation, out var output, out var diagnostics);
        return (output, [.. diagnostics, .. output.GetDiagnostics()]);
    }
}