// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Collections;
using System.Collections.Concurrent;
using System.Collections.Frozen;
using System.Collections.Immutable;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.Json.Nodes;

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

    private const string Usings = """
        using System.Collections.Concurrent;
        using System.Collections.Frozen;
        using System.Collections.ObjectModel;
        using System.Text.Json;
        using System.Text.Json.Nodes;

        """;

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
    [InlineData("System.Numerics.BigInteger")]
    [InlineData("TimeZoneInfo")]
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

    /// <summary><c>BuiltInTypes</c> says at compile time what <c>CollectionTypes</c> can make when the tests run.</summary>
    [Theory]
    [MemberData(nameof(CollectionsOfInt))]
    public void MemberType_EveryCollection_IsSupported(Type type)
    {
        var name = TypeName.Of(type);

        Assert.NotNull(Generate(Usings + $"[GenerateStrategy] public partial record Outer({name} Member);", "Outer"));
    }

    /// <summary>A reproduction is a file that has to compile, and to make the same value again.</summary>
    [Theory]
    [MemberData(nameof(CollectionsOfInt))]
    [InlineData(typeof(Queue<string>))]
    [InlineData(typeof(FrozenSet<string>))]
    [InlineData(typeof(FrozenDictionary<string, KeyValuePair<int, string>>))]
    [InlineData(typeof(ReadOnlyMemory<char>))]
    [InlineData(typeof(JsonElement))]
    [InlineData(typeof(JsonNode))]
    [InlineData(typeof(JsonObject))]
    [InlineData(typeof(JsonArray))]
    [InlineData(typeof(JsonValue))]
    [InlineData(typeof(JsonDocument))]
    public void Reproduction_OfAnyCollectionOrJson_MakesTheSameValue(Type type)
    {
        SplittableRandom random = new(1UL);
        var strategy = TypeStrategies.OfSize(type, 0, 4) ?? TypeStrategies.For(type);
        List<object> values = [.. Enumerable.Range(0, 10).Select(_ => strategy.GenerateBoxed(ConjectureData.ForGeneration(random.Split()))!)];
        CSharpLiteral literal = new();
        var name = literal.Name(type);
        var methods = values.Select((value, i) => $"public static {name} Make{i}() {{ {name} value = {literal.Of(value, type)}; return value; }}");
        var source = string.Concat(literal.Usings.Select(static ns => $"using {ns}; ")) + $"public static class Made {{ {string.Join(" ", methods)} }}";

        var (compilation, diagnostics) = Compile(source);

        Assert.DoesNotContain(diagnostics, d => d.Severity >= DiagnosticSeverity.Error);
        using MemoryStream stream = new();
        compilation.Emit(stream);
        var made = Assembly.Load(stream.ToArray()).GetType("MyApp.Made")!;
        Assert.Equal(values.Select(Show), values.Select((_, i) => Show(made.GetMethod($"Make{i}")!.Invoke(null, null)!)));

        // The order of a ConcurrentDictionary depends on how it was filled.
        static string Show(object value)
        {
            return ValueDisplay.Format(value is ConcurrentDictionary<int, string> entries ? new SortedDictionary<int, string>(entries) : value);
        }
    }

    public static TheoryData<Type> CollectionsOfInt()
    {
        return
        [
            .. CollectionTypes.Lists.Concat(CollectionTypes.Sets).Concat(CollectionTypes.SortedSets).Select(static type => type.MakeGenericType(typeof(int))),
            .. CollectionTypes.Dictionaries.Concat(CollectionTypes.SortedDictionaries).Select(static type => type.MakeGenericType(typeof(int), typeof(string))),
        ];
    }

    [Theory]
    [InlineData("int[]")]
    [InlineData("List<int>")]
    [InlineData("IReadOnlyList<string>")]
    [InlineData("ISet<int>")]
    [InlineData("Dictionary<int, string>")]
    [InlineData("ImmutableArray<int>")]
    [InlineData("List<Inner>")]
    [InlineData("Dictionary<string, List<int>>")]
    public void MemberWithStrategySize_HasThatManyItems(string type)
    {
        AssertSizes($"[GenerateStrategy] public partial record Outer([StrategySize(2, 4)] {type} Member);");
        AssertSizes($"[GenerateStrategy] public partial record Outer([property: StrategySize(2, 4)] {type} Member);");
        AssertSizes($"[GenerateStrategy] public partial class Outer {{ [StrategySize(2, 4)] public {type} Member {{ get; init; }} }}");

        static void AssertSizes(string source)
        {
            var sizes = GenerateMany(Inner + source, "Outer").Select(static outer => ((IEnumerable)GetMember(outer)!).Cast<object>().Count());
            Assert.Equal([2, 3, 4], sizes.Distinct().Order());
        }
    }

    [Theory]
    [InlineData("System.Numerics.BigInteger")]
    [InlineData("System.Numerics.BigInteger?")]
    [InlineData("Int128")]
    [InlineData("Int128?")]
    public void LargeNumberWithStrategyRange_StaysInTheRange(string type)
    {
        var values = GenerateMany($"[GenerateStrategy] public partial record Outer([StrategyRange(5, 7)] {type} Member);", "Outer").Select(GetMember);

        Assert.Equal(["5", "6", "7"], values.Where(static value => value is not null).Select(static value => value!.ToString()).Distinct().Order());
    }

    private static object? GetMember(object? outer)
    {
        return outer!.GetType().GetProperty("Member")!.GetValue(outer);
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
    [InlineData("record Command")]
    [InlineData("record Command()")]
    [InlineData("class Command")]
    [InlineData("class Command()")]
    [InlineData("class Command { public Command() { } }")]
    [InlineData("class Command { public int Count { get; } }")]
    [InlineData("struct Command")]
    public void TypeWithoutMembers_GeneratesValues(string type)
    {
        var body = type.EndsWith('}') ? "" : ";";
        Assert.NotNull(Generate($"[GenerateStrategy] public partial {type}{body}", "Command"));
    }

    [Theory]
    [InlineData("MyApp")]
    [InlineData("")]
    public void Hierarchy_SubtypeWithoutMembers_GeneratesEachSubtype(string ns)
    {
        var values = GenerateMany("""
            [GenerateStrategy] public abstract partial record Command;
            [GenerateStrategy] public sealed partial record Add(int Amount) : Command;
            [GenerateStrategy] public sealed partial record Read : Command;
            [GenerateStrategy] public sealed partial record Clear() : Command;
            """, "Command", ns);

        Assert.Equal(["Add", "Clear", "Read"], values.Select(value => value!.GetType().Name).Distinct().Order());
    }

    [Theory]
    [InlineData("public int X { get; set; }")]
    [InlineData("private Command() { }")]
    public void TypeWithoutMembers_ValueWouldBeMissed_ReportsCon200(string member)
    {
        var (_, diagnostics) = Compile($"[GenerateStrategy] public partial class Command {{ {member} }}");

        Assert.Contains(diagnostics, d => d.Id == "CON200");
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
    [InlineData("SortedSet<(int, string)>")]
    [InlineData("System.Text.Json.Nodes.JsonNode")]
    [InlineData("System.Text.Json.JsonElement")]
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
    [InlineData("SortedSet<Uri>", "CON312")]
    public void StrategyFor_UnsupportedType_Reports(string type, string id)
    {
        var (_, diagnostics) = Compile($$"""class Tests { Strategy<{{type}}> S() => Strategy.For<{{type}}>(); }""");

        Assert.Single(diagnostics, d => d.Id == id);
    }

    [Theory]
    [InlineData("List<int>", "Lists(Strategy.Constant(7)")]
    [InlineData("IReadOnlyList<int>", "Lists(Strategy.Constant(7)")]
    [InlineData("IEnumerable<int>", "Lists(Strategy.Constant(7)")]
    [InlineData("IReadOnlySet<int>", "Sets(Strategy.Constant(7)")]
    [InlineData("ISet<int>", "Sets(Strategy.Constant(7)")]
    [InlineData("IReadOnlyDictionary<int, int>", "Dictionaries(Strategy.Constant(7), Strategy.Constant(1)")]
    public void Override_CollectionForAnInterface_IsUsed(string type, string strategy)
    {
        var source = $$"""
            [GenerateStrategy] public partial record Outer({{type}} Items);
            public class Tests
            {
                public static object Run() => Strategy.For<Outer>(c => c.Override(x => x.Items, Strategy.{{strategy}}, 1, 1))).Sample().Items;
            }
            """;

        var (compilation, diagnostics) = Compile(source);
        Assert.DoesNotContain(diagnostics, d => d.Severity >= DiagnosticSeverity.Warning);
        using MemoryStream stream = new();
        Assert.True(compilation.Emit(stream).Success);
        var assembly = Assembly.Load(stream.ToArray());
        RuntimeHelpers.RunModuleConstructor(assembly.ManifestModule.ModuleHandle);

        var items = (System.Collections.IEnumerable)assembly.GetType("MyApp.Tests")!.GetMethod("Run")!.Invoke(null, null)!;

        Assert.StartsWith("7", Assert.Single(items.Cast<object>()).ToString()!.TrimStart('['));
    }

    [Fact]
    public void StrategyFor_TypeParameter_NoDiagnostic()
    {
        var (_, diagnostics) = Compile("class Tests { Strategy<T> S<T>() => Strategy.For<T>(); }");

        Assert.DoesNotContain(diagnostics, d => d.Severity >= DiagnosticSeverity.Warning);
    }

    private static object? Generate(string source, string typeName)
    {
        return GenerateMany(source, typeName).Last();
    }

    private static IEnumerable<object?> GenerateMany(string source, string typeName, string ns = "MyApp")
    {
        var (compilation, diagnostics) = Compile(source, ns);
        Assert.DoesNotContain(diagnostics, d => d.Severity >= DiagnosticSeverity.Warning && d.Id != "CS8618");

        using MemoryStream stream = new();
        Assert.True(compilation.Emit(stream).Success);
        var assembly = Assembly.Load(stream.ToArray());
        RuntimeHelpers.RunModuleConstructor(assembly.ManifestModule.ModuleHandle);
        var strategy = TypeStrategies.For(assembly.GetType(ns.Length == 0 ? typeName : $"{ns}.{typeName}", throwOnError: true)!);
        SplittableRandom random = new(1UL);
        return Enumerable.Range(0, 200).Select(_ => strategy.GenerateBoxed(ConjectureData.ForGeneration(random.Split())));
    }

    private static (Compilation Compilation, ImmutableArray<Diagnostic> Diagnostics) Compile(string source, string ns = "MyApp")
    {
        var code = ns.Length == 0
            ? Preamble.Replace("namespace MyApp;", "") + source
            : Preamble.Replace("namespace MyApp;", $"namespace {ns} {{") + source + "}";
        var references = ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!)
            .Split(Path.PathSeparator)
            .Where(path => Path.GetFileName(path) is var file && (file.StartsWith("System.") || file == "Conjecture.Core.dll"))
            .Select(path => MetadataReference.CreateFromFile(path));
        // A name of its own, because the provider search goes through every loaded assembly.
        var compilation = CSharpCompilation.Create(
            "Generated" + Guid.NewGuid().ToString("N"),
            [CSharpSyntaxTree.ParseText(code)],
            references,
            // CS0436: .NET 11 has a UnionAttribute of its own.
            // CS1701: on .NET 11, Conjecture.Core still refers to .NET 10. The SDK turns this warning off for every project.
            new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable)
                .WithSpecificDiagnosticOptions([new("CS0436", ReportDiagnostic.Suppress), new("CS1701", ReportDiagnostic.Suppress)]));

        CSharpGeneratorDriver
            .Create(new StrategyProviderGenerator(), new GenerateForGenerator(), new PropertyStrategyRegistryGenerator(), new PlainTypeGenerator())
            .RunGeneratorsAndUpdateCompilation(compilation, out var output, out var diagnostics);
        return (output, [.. diagnostics, .. output.GetDiagnostics()]);
    }
}