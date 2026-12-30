// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Collections;
using System.Collections.Immutable;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.Loader;

using Conjecture.Internal;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Conjecture.Generators.Tests;

/// <summary>Generates types of a production project that doesn't know Conjecture, for the tests in another project.</summary>
public sealed class PlainTypeGeneratorTests
{
    private const string Usings = """
        #nullable enable
        using System;
        using System.Collections.Generic;
        using System.ComponentModel.DataAnnotations;
        using System.Linq;

        """;

    private const string Order = """
        public record Line(string Product, int Quantity);
        public record Order(Guid Id, List<Line> Lines);
        """;

    private const string PropertyTestAttribute = """
        public class PropertyTestAttribute : System.Attribute, Conjecture.IPropertyTest
        {
            public int MaxExamples { get; set; }
            public ulong Seed { get; set; }
            public bool SaveExamples { get; set; }
            public int DeadlineMilliseconds { get; set; }
            public bool UseTargeting { get; set; }
            public double TargetingProportion { get; set; }
        }
        """;

    [Theory]
    [InlineData("public record Target(int X, string Y);")]
    [InlineData("public class Target { public int X { get; set; } public string Y { get; init; } = \"\"; }")]
    [InlineData("public class Target { public required string Y { get; set; } }")]
    [InlineData("public class Target { public int X; }")]
    [InlineData("public class Target(int x) { public int X => x; }")]
    [InlineData("public class Target { }")]
    [InlineData("public struct Target { public int X { get; set; } }")]
    [InlineData("public readonly struct Target(decimal amount) { public decimal Amount { get; } = amount; }")]
    [InlineData("public record Target(Inner Value); public record Inner(int X);")]
    [InlineData("public record Target(Dictionary<string, (Inner, DateOnly)> Values, Inner[] More); public record Inner(int X);")]
    [InlineData("public class Outer { public record Target(int X); }", "Outer.Target")]
    [InlineData("public record Page<T>(List<T> Items); public record Target(int X);", "Page<Target>")]
    [InlineData("public record Target(int @class, string @event); ")]
    [InlineData("public class Target { public int @class { get; set; } }")]
    [InlineData("internal record Target(int X);")]
    [InlineData("public class Target { internal Target(int x) { } }")]
    [InlineData("public abstract record Target; public record One(int X) : Target; public record Two : Target;")]
    [InlineData("public abstract record Target { private Target() { } public record One(int X) : Target; public record Two(string Y) : Target; }")]
    [InlineData("public interface Target; public record One(int X) : Target; public struct Two : Target;")]
    [InlineData("public abstract record Result<T>; public record Success<T>(T Value) : Result<T>; public record Failure<T>(string Error) : Result<T>;", "Result<int>")]
    [InlineData("public abstract record Result<T> { public record Success(T Value) : Result<T>; public record Failure(string Error) : Result<T>; }", "Result<int>")]
    [InlineData("public abstract record Result<A, B>; public record Left<B, A>(A Value) : Result<A, B>;", "Result<int, string>")]
    [InlineData("public record Target(int X, Target? Next);")]
    [InlineData("public record Target(int X, List<Target> Children);")]
    [InlineData("public class Target { public Dictionary<string, Target> Children { get; set; } = []; public Target[]? Others { get; set; } }")]
    [InlineData("public record Target(Other? Other); public record Other(Target? Target);")]
    [InlineData("public abstract record Target; public record Num(int X) : Target; public record Add(Target Left, Target Right) : Target;")]
    [InlineData("public abstract record Target; public record Box(Inner Inner) : Target; public record Inner(Target? Target); public record Add(Target Left, Target Right) : Target;")]
    [InlineData("public record struct Target(int X, (int, Inner)? Pair); public record Inner(Target? Next);")]
    public void PlainType_InAnotherProject_GeneratesDifferentValues(string production, string type = "Target")
    {
        var values = Generate(production, $"class Tests {{ static object Used() => Strategy.For<{type}>(); }}", type);

        Assert.All(values, Assert.NotNull);
    }

    [Theory]
    [InlineData("[PropertyTest] public void Test(Order order) { }")]
    [InlineData("[PropertyTest] public void Test(Dictionary<int, Order[]> orders) { }")]
    [InlineData("static object Used() => Strategy.For<Order>();")]
    [InlineData("static object Used() => Strategy.For<Order>(c => c.Override(o => o.Id, Strategy.Guids()));")]
    [InlineData("static object Used() => global::Conjecture.Strategy.For<List<Order>>();")]
    [InlineData("static Func<Strategy<Order>> used = Strategy.For<Order>;")]
    [InlineData("static object Used() => For<Order>();")]
    public void PlainType_NamedByATest_IsGenerated(string member)
    {
        Assert.NotEmpty(Generate(Order, $"class Tests {{ {member} }}", "Order"));
    }

    [Fact]
    public void PlainType_NamedByTheAssembly_IsGenerated()
    {
        Assert.NotEmpty(Generate(Order, "[assembly: GenerateStrategy<Order>]", "Order"));
    }

    [Theory]
    [InlineData("class Tests { static object Used<T>() => Strategy.For<T>(); }")]
    [InlineData("class Tests<T> { [PropertyTest] public void Test(List<T> value) { } }")]
    [InlineData("class Tests { [PropertyTest] public void Test([FromMethod(\"Orders\")] Order order) { } }")]
    [InlineData("class Tests { [PropertyTest] public void Test(int x, List<string> y) { } }")]
    [InlineData("class Other { public static void For<T>() { } } class Tests { static void Used() => Other.For<Order>(); }")]
    public void TestWithoutNewType_GeneratesNothing(string test)
    {
        var (output, diagnostics) = Compile(Order, test);

        Assert.Empty(diagnostics);
        Assert.DoesNotContain(output.SyntaxTrees, static tree => tree.FilePath.EndsWith("PlainTypeStrategies.g.cs", StringComparison.Ordinal));
    }

    [Fact]
    public void Properties_WithAndWithoutParameter_AllGetValues()
    {
        var values = Generate(
            "public class Target(int id) { public int Id { get; } = id; public int Id2 { get; set; } public required int Id3 { get; init; } public int Computed => 7; }",
            "class Tests { object Used() => Strategy.For<Target>(); }",
            "Target");

        Assert.All(["Id", "Id2", "Id3"], name => Assert.True(values.Select(value => Get(value, name)).Distinct().Count() > 10));
    }

    [Fact]
    public void InheritedProperty_GetsValues()
    {
        var values = Generate("public class Base { public int X { get; set; } } public class Target : Base;", "class Tests { object Used() => Strategy.For<Target>(); }", "Target");

        Assert.True(values.Select(static value => Get(value, "X")).Distinct().Count() > 10);
    }

    [Fact]
    public void NullableReference_IsSometimesNull_AndOthersNever()
    {
        var values = Generate("public record Target(string? A, string B, Inner? C, Inner D); public record Inner(int X);", "class Tests { object Used() => Strategy.For<Target>(); }", "Target");

        Assert.All(["A", "C"], name => Assert.InRange(values.Count(value => Get(value, name) is null), 1, 60));
        Assert.All(["B", "D"], name => Assert.DoesNotContain(values, value => Get(value, name) is null));
    }

    [Fact]
    public void Hierarchy_GeneratesEverySubtype()
    {
        const string production = "public abstract record Target; public abstract record Middle : Target; public record A : Target; public record B : Middle; public record C(Target X, Target Y) : Middle;";

        var values = Generate(production, "class Tests { object Used() => Strategy.For<Target>(); }", "Target");

        Assert.Equal(["A", "B", "C"], values.Select(static value => value!.GetType().Name).Distinct().Order());
    }

    // Roslyn 5.0 can't compile `closed`, so the tests say which types are closed. tests/PackageSmokeTest uses real ones.
    [Theory]
    [InlineData("internal record One(int X) : Target;", "Target", "One")]
    [InlineData("internal record One(int X) : Target;", "List<Target?>", "One")]
    [InlineData("internal record One(int X) : Target; public record Outer(Inner Inner); public record Inner(Target[] Targets);", "Outer", "One")]
    [InlineData("public abstract record Middle : Target; internal record One : Middle;", "Target", "One")]
    [InlineData("internal record One : Target; internal record Two : Target;", "Target", "One, Two")]
    [InlineData("public class Outer { private record One : Target; }", "Target", "One")]
    [InlineData("internal record One(int X) : Target;", "Target", "", true)]
    [InlineData("internal record One : Seen;", "Target", "")]
    [InlineData("public record One(Target? Next) : Target;", "Target", "")]
    [InlineData("public abstract record Open; public record One : Open; internal record Two : Open;", "Open", "")]
    public void ClosedType_WithSubtypesOutOfSight_FindsThem(string subtypes, string type, string expected, bool isFriend = false)
    {
        var (compilation, errors) = CreateTestCompilation($"public abstract record Target; public record Seen : Target; {subtypes}", $"class Tests {{ {type} value = null!; }}", isFriend);
        Assert.Empty(errors);
        PlainTypes types = new(compilation, static type => type.Name == "Target");
        var used = ((IFieldSymbol)compilation.GetTypeByMetadataName("Tests")!.GetMembers("value").Single()).Type;

        var found = types.FindIncompleteClosedTypes(used, new(SymbolEqualityComparer.Default));

        Assert.Equal(expected, string.Join(", ", found.SelectMany(static closed => closed.Hidden).Select(static hidden => hidden.Name)));
    }

    [Theory]
    [InlineData("internal record One : Target;", "public, or add [InternalsVisibleTo] for this project")]
    [InlineData("public class Outer { internal record One : Target; }", "public, or add [InternalsVisibleTo] for this project")]
    [InlineData("public class Outer { private record One : Target; }", "public, or write a provider for 'Target' with [DefaultStrategy]")]
    [InlineData("internal class Outer { protected record One : Target; }", "public, or write a provider for 'Target' with [DefaultStrategy]")]
    [InlineData("class Outer { private class Inner { public record One : Target; } }", "public, or write a provider for 'Target' with [DefaultStrategy]")]
    [InlineData("file record One : Target;", "public, or write a provider for 'Target' with [DefaultStrategy]")]
    [InlineData("internal record One : Target; class Outer { private record Two : Target; }", "public, or write a provider for 'Target' with [DefaultStrategy]")]
    public void SubtypesOutOfSight_AdviceWorksForAllOfThem(string subtypes, string expected)
    {
        var (compilation, _) = CreateTestCompilation($"public abstract record Target; public record Seen : Target; {subtypes}", "class Tests { Target value = null!; }", isFriend: false);
        PlainTypes types = new(compilation, static _ => true);
        var used = ((IFieldSymbol)compilation.GetTypeByMetadataName("Tests")!.GetMembers("value").Single()).Type;

        var found = Assert.Single(types.FindIncompleteClosedTypes(used, new(SymbolEqualityComparer.Default)));

        Assert.Equal(expected, types.HowToShow(found.Symbol, found.Hidden));
    }

    [Fact]
    public void ClosedType_WithDefaultStrategy_IsComplete()
    {
        var (compilation, _) = CreateTestCompilation(
            "public abstract record Target; public record Seen : Target; internal record One : Target;",
            "[DefaultStrategy] public class Targets : IStrategyProvider<Target> { public Strategy<Target> Create() => Strategy.For<Target>(); }",
            isFriend: false);
        PlainTypes types = new(compilation, static _ => true);

        Assert.Empty(types.FindIncompleteClosedTypes(types.Defaults.Keys.Single(), new(SymbolEqualityComparer.Default)));
    }

    [Fact]
    public void Tree_GoesDeeperThanOneLevel_AndEnds()
    {
        var values = Generate("public record Target(int X, List<Target> Children);", "class Tests { object Used() => Strategy.For<Target>(); }", "Target");

        var sizes = values.Select(Count).ToList();
        Assert.Contains(sizes, static size => size == 1);
        Assert.Contains(values, static value => Depth(value) >= 3);
        Assert.All(sizes, static size => Assert.InRange(size, 1, 500));

        static int Count(object? tree) => 1 + ((IEnumerable)Get(tree, "Children")!).Cast<object>().Sum(Count);
        static int Depth(object? tree) => 1 + ((IEnumerable)Get(tree, "Children")!).Cast<object>().Select(Depth).DefaultIfEmpty(0).Max();
    }

    [Fact]
    public void Range_OnProductionType_IsRespected()
    {
        var values = Generate("public record Target([Range(1, 500)] int A, [property: Range(1, 500)] int B, [StringLength(3)] string? C);", "class Tests { object Used() => Strategy.For<Target>(); }", "Target");

        Assert.All(values, static value =>
        {
            Assert.InRange((int)Get(value, "A")!, 1, 500);
            Assert.InRange((int)Get(value, "B")!, 1, 500);
            Assert.InRange(((string?)Get(value, "C"))?.Length ?? 0, 0, 3);
        });
    }

    [Theory]
    [InlineData("Strategy.For<Line>(c => c.Override(l => l.Quantity, Strategy.Integers(1, 5)))")]
    [InlineData("Strategy.For<Line>().Where(l => l.Quantity > 0).Select(l => l with { Quantity = 1 + l.Quantity % 5 })")]
    [InlineData("Strategy.For<List<Line>>().Select(l => new Line(\"\", 1 + l.Count % 5))")]
    [InlineData("Strategy.Integers(1, 5).Select(n => new Line(\"\", n))")]
    public void DefaultStrategy_IsUsedEverywhere(string strategy)
    {
        var test = $$"""
            [DefaultStrategy] class Lines : IStrategyProvider<Line> { public Strategy<Line> Create() => {{strategy}}; }
            class Tests { static object Used() => Strategy.For<Order>(); }
            """;

        var orders = Generate(Order, test, "Order");
        var lines = Generate(Order, test, "Line");

        Assert.All(lines, static line => Assert.InRange((int)Get(line, "Quantity")!, 1, 5));
        Assert.All(
            orders.SelectMany(static order => ((IEnumerable)Get(order, "Lines")!).Cast<object>()),
            static line => Assert.InRange((int)Get(line, "Quantity")!, 1, 5));
    }

    [Fact]
    public void DefaultStrategy_ForAMemberWithoutStrategy_IsUsed()
    {
        var values = Generate(
            "public record Target(System.IO.Stream Body, IClock Clock); public interface IClock;",
            """
            [DefaultStrategy] public class Bodies : IStrategyProvider<System.IO.Stream> { public Strategy<System.IO.Stream> Create() => Strategy.Compose<System.IO.Stream>(_ => new System.IO.MemoryStream()); }
            [DefaultStrategy] public class Clocks : IStrategyProvider<IClock> { public Strategy<IClock> Create() => Strategy.Compose<IClock>(_ => new Clock()); }
            public class Clock : IClock;
            class Tests { object Used() => Strategy.For<Target>(); }
            """,
            "Target");

        Assert.All(values, static value => Assert.IsType<MemoryStream>(Get(value, "Body")));
    }

    [Fact]
    public void DefaultStrategy_ThatCallsItselfWhileItGenerates_SaysWhy()
    {
        var error = Assert.ThrowsAny<Exception>(static () => Generate(
            Order,
            "[DefaultStrategy] class Lines : IStrategyProvider<Line> { public Strategy<Line> Create() => Strategy.Compose<Line>(c => c.Generate(Strategy.For<Line>())); }",
            "Line"));

        Assert.Contains("Lines calls Strategy.For<Line>() while it generates a value", error.Message);
    }

    [Theory]
    [InlineData("[DefaultStrategy] class Bad;", "it doesn't implement IStrategyProvider<T>")]
    [InlineData("[DefaultStrategy] class Bad(int x) : IStrategyProvider<Line> { public Strategy<Line> Create() => null!; }", "it has no constructor without parameters")]
    [InlineData("[DefaultStrategy] class Bad<T> : IStrategyProvider<Line> { public Strategy<Line> Create() => null!; }", "it is generic")]
    [InlineData("class Tests { [DefaultStrategy] class Bad : IStrategyProvider<Line> { public Strategy<Line> Create() => null!; } }", "it is private")]
    [InlineData("[DefaultStrategy] class Bad : IStrategyProvider<int> { public Strategy<int> Create() => null!; }", "Conjecture has a strategy for 'int'")]
    [InlineData("""
        [DefaultStrategy] class A : IStrategyProvider<Line> { public Strategy<Line> Create() => null!; }
        [DefaultStrategy] class B : IStrategyProvider<Line> { public Strategy<Line> Create() => null!; }
        """, "'A' is already the default for 'Line'")]
    public void DefaultStrategy_ThatCantWork_IsReported(string test, string reason)
    {
        var (_, diagnostics) = Compile(Order, test);

        Assert.Contains(reason, Assert.Single(diagnostics, static d => d.Id == "CON314").GetMessage());
    }

    [Theory]
    [InlineData("public interface Target;", "CON310", "it is an interface, and no type in its project implements it")]
    [InlineData("public abstract class Target;", "CON311", "it is abstract, and no type in its project inherits from it")]
    [InlineData("public class Target { private Target() { } }", "CON312", "it has no public constructor")]
    [InlineData("public record Target(int X, Target Next);", "CON312", "it always contains another one, so its values never end")]
    [InlineData("public record Target(Other Other); public record Other(Target Target);", "CON312", "always contains another one")]
    [InlineData("public abstract record Target; public record Add(Target Left, Target Right) : Target;", "CON311", "always contains another one")]
    [InlineData("public record Target(List<Inner> Inner); public record Inner(System.IO.Stream Body);", "CON312", "'Inner.Body' is 'System.IO.Stream', which is a .NET type without a strategy")]
    [InlineData("public static class Outer { private class Hidden; } public record Target(SortedSet<Uri> X);", "CON312", "which needs items that have an order")]
    [InlineData("public record Target(Func<int> F);", "CON312", "'Target.F' is 'System.Func<int>', which")]
    [InlineData("public ref struct Target;", "CON312", "")]
    public void PlainType_WithoutStrategy_SaysWhy(string production, string id, string reason)
    {
        var (_, diagnostics) = Compile(production, "class Tests { static object Used() => Strategy.For<Target>(); }");

        Assert.Contains(reason, Assert.Single(diagnostics, static d => d.Id.StartsWith("CON", StringComparison.Ordinal)).GetMessage());
        Assert.Contains(diagnostics, d => d.Id == id);
    }

    [Theory]
    [InlineData("internal record Target(int X);", "it isn't public")]
    [InlineData("public class Target { internal Target() { } }", "it has no public constructor")]
    [InlineData("public abstract record Target; internal record One(int X) : Target;", "it is abstract, and this project can't see the types that inherit from it. Make them public", "CON311")]
    [InlineData("public interface Target; internal record One(int X) : Target;", "it is an interface, and this project can't see the types that implement it. Make them public", "CON310")]
    public void InternalType_WithoutAccess_SaysWhy(string production, string reason, string id = "CON312")
    {
        var (_, diagnostics) = Compile(production, "class Tests { static object Used() => Strategy.For<Target>(); }", isFriend: false);

        Assert.Contains(reason, Assert.Single(diagnostics, d => d.Id == id).GetMessage());
    }

    [Fact]
    public void PrivateTypeInTheTestProject_SaysWhy()
    {
        var (_, diagnostics) = Compile("", "class Tests { record Target(int X); static object Used() => Strategy.For<Target>(); }");

        Assert.Contains("it is private. Make it internal or public", Assert.Single(diagnostics).GetMessage());
    }

    [Fact]
    public void Override_OfAPropertyThatIsNotGenerated_SaysWhichOnesAre()
    {
        // A test runs it while it looks for a failing example.
        var error = Assert.ThrowsAny<Exception>(static () => Run(
            "public record Target(int A, int B) { public int Sum => A + B; }",
            """
            public class Tests
            {
                public static object Run()
                {
                    Property.ForAll(Strategy.For<Target>(c => c.Override(t => t.Sum, Strategy.Constant(1))), static _ => { }).GetAwaiter().GetResult();
                    return 0;
                }
            }
            """));

        Assert.DoesNotContain("Falsifying example", error.ToString());
        Assert.Contains("Target.Sum can't be overridden", error.ToString());
        Assert.Contains("What can be: A, B.", error.ToString());
    }

    [Theory]
    [InlineData("public record Target(int A);", "A", "Strategy.Constant(7)")]
    [InlineData("public class Target(int a) { public int A { get; } = a; }", "A", "Strategy.Constant(7)")]
    [InlineData("public class Target { public int A { get; set; } }", "A", "Strategy.Constant(7)")]
    [InlineData("public class Target { public int A; }", "A", "Strategy.Constant(7)")]
    [InlineData("public class Target(IEnumerable<int> a) { public IReadOnlyList<int> A { get; } = [.. a]; }", "A.Single()", "Strategy.Lists(Strategy.Constant(7), 1, 1)")]
    public void Override_IsUsed(string production, string value, string strategy)
    {
        var property = value.Split('.')[0];

        Assert.Equal(7, Run(production, $$"""public class Tests { public static object Run() => Strategy.For<Target>(c => c.Override(t => t.{{property}}, {{strategy}})).Sample().{{value}}; }"""));
    }

    [Fact]
    public void Constructor_ThatThrows_ShowsTheValuesInTheFailure()
    {
        var message = (string)Run(
            "public class Percent { public Percent(int value) { ArgumentOutOfRangeException.ThrowIfGreaterThan(value, 100); } } public record Discount(string Name, Percent Percent);",
            """
            public class Tests
            {
                public static object Run()
                {
                    try { Property.ForAll(Strategy.For<Discount>(), _ => true, new ConjectureSettings { SaveExamples = false }).GetAwaiter().GetResult(); return ""; }
                    catch (PropertyFailedException failure) { return failure.Message + failure.InnerException; }
                }
            }
            """)!;

        Assert.Contains("value = <new Percent(value: 101) throws the exception below.", message);
        Assert.Contains("ArgumentOutOfRangeException", message);
    }

    [Fact]
    public void TypeWithTheAttribute_IsLeftToTheOtherGenerator()
    {
        var (output, diagnostics) = Compile("", "[GenerateStrategy] public partial record Target(int X); class Tests { static object Used() => Strategy.For<Target>(); }");

        Assert.Empty(diagnostics);
        Assert.DoesNotContain(output.SyntaxTrees, static tree => tree.FilePath.EndsWith("PlainTypeStrategies.g.cs", StringComparison.Ordinal));
    }

    [Fact]
    public void Generator_AfterAnUnrelatedEdit_WritesNothingNew()
    {
        var (compilation, _) = CreateTestCompilation(Order, "class Tests { static object Used() => Strategy.For<Order>(); }", isFriend: true);
        GeneratorDriver driver = CSharpGeneratorDriver.Create([new PlainTypeGenerator().AsSourceGenerator()], driverOptions: new(default, trackIncrementalGeneratorSteps: true));
        driver = driver.RunGenerators(compilation);

        driver = driver.RunGenerators(compilation.AddSyntaxTrees(CSharpSyntaxTree.ParseText("class Unrelated;")));

        var outputs = driver.GetRunResult().Results.Single().TrackedOutputSteps.SelectMany(static step => step.Value).SelectMany(static step => step.Outputs);
        Assert.All(outputs, static output => Assert.Contains(output.Reason, new[] { IncrementalStepRunReason.Cached, IncrementalStepRunReason.Unchanged }));
    }

    private static object? Get(object? value, string property)
    {
        return value!.GetType().GetProperty(property)!.GetValue(value);
    }

    private static List<object?> Generate(string production, string test, string type)
    {
        var (output, diagnostics) = Compile(production, test);
        Assert.Empty(diagnostics.Select(static d => d.ToString()));
        // Names the type as C# does, because reflection has other names for generic and nested types.
        var probe = output.AddSyntaxTrees(CSharpSyntaxTree.ParseText($$"""{{Usings}} public static class Probe { public static Type Type => typeof({{type}}); }"""));
        var target = (Type)Load(probe).GetType("Probe")!.GetProperty("Type")!.GetValue(null)!;
        var strategy = TypeStrategies.For(target);
        SplittableRandom random = new(1UL);
        return [.. Enumerable.Range(0, 200).Select(_ => strategy.GenerateBoxed(ConjectureData.ForGeneration(random.Split())))];
    }

    [Theory]
    [InlineData("Tests")]
    [InlineData("InheritedTests")]
    public void Parameter_IsGenerated_BeforeAnyCodeOfTheTestProjectRuns(string testClass)
    {
        var (output, diagnostics) = Compile(
            "public record Customer(string Name); public abstract class SharedTests<T> { public static void Test(T value) { } }",
            """
            public static class Tests { [PropertyTest] public static void Test(Customer value) { } }
            public class InheritedTests : SharedTests<Customer>;
            """);
        Assert.Empty(diagnostics.Select(static d => d.ToString()));
        var test = Load(output, initialize: false).GetType(testClass)!
            .GetMethod("Test", BindingFlags.Public | BindingFlags.Static | BindingFlags.FlattenHierarchy)!;

        // MSTest makes the test class after this, and a static test has none. So nothing has run the module initializers yet.
        var arguments = SharedParameterStrategyResolver.Resolve(test.GetParameters(), ConjectureData.ForGeneration(new SplittableRandom(1UL)));

        Assert.Equal("Customer", Assert.Single(arguments).GetType().Name);
    }

    private static object? Run(string production, string test)
    {
        var (output, diagnostics) = Compile(production, test);
        Assert.Empty(diagnostics.Select(static d => d.ToString()));
        return Load(output).GetType("Tests")!.GetMethod("Run")!.Invoke(null, null);
    }

    private static Assembly Load(Compilation compilation, bool initialize = true)
    {
        AssemblyLoadContext context = new(null);
        context.Resolving += static (_, name) => name.Name == "Conjecture.Core" ? typeof(Strategy).Assembly : null;
        var production = compilation.References.OfType<CompilationReference>().Single().Compilation;
        LoadInto(context, production);
        var assembly = LoadInto(context, compilation);
        if (initialize)
        {
            RuntimeHelpers.RunModuleConstructor(assembly.ManifestModule.ModuleHandle);
        }

        return assembly;
    }

    private static Assembly LoadInto(AssemblyLoadContext context, Compilation compilation)
    {
        using MemoryStream stream = new();
        var result = compilation.Emit(stream);
        Assert.True(result.Success, string.Join("\n", result.Diagnostics));
        stream.Position = 0;
        return context.LoadFromStream(stream);
    }

    private static (Compilation Output, List<Diagnostic> Diagnostics) Compile(string production, string test, bool isFriend = true)
    {
        var (compilation, errors) = CreateTestCompilation(production, test, isFriend);
        Assert.Empty(errors);
        CSharpGeneratorDriver
            .Create(new StrategyProviderGenerator(), new GenerateForGenerator(), new PropertyStrategyRegistryGenerator(), new PlainTypeGenerator())
            .RunGeneratorsAndUpdateCompilation(compilation, out var output, out var diagnostics);
        return (output, [.. diagnostics, .. output.GetDiagnostics().Where(static d => d.Severity >= DiagnosticSeverity.Warning && d.Id != "CS9306" && d.Id != "CS0649" && d.Id != "CS0169" && d.Id != "CS0414")]);
    }

    private static (Compilation Compilation, ImmutableArray<Diagnostic> Errors) CreateTestCompilation(string production, string test, bool isFriend)
    {
        var id = Guid.NewGuid().ToString("N");
        // IPropertyTest is internal, so an attribute that implements it needs a name that Conjecture.Core knows.
        var usesAttribute = test.Contains("[PropertyTest]", StringComparison.Ordinal);
        var testName = usesAttribute ? "Conjecture.NUnit" : "Tests" + id;
        // CS1701: on .NET 11, Conjecture.Core still refers to .NET 10. The SDK turns this warning off for every project.
        var options = new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary, nullableContextOptions: NullableContextOptions.Enable)
            .WithSpecificDiagnosticOptions([new("CS1701", ReportDiagnostic.Suppress)]);
        List<MetadataReference> system = [.. ((string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES")!)
            .Split(Path.PathSeparator)
            .Where(static path => Path.GetFileName(path).StartsWith("System.", StringComparison.Ordinal))
            .Select(static path => MetadataReference.CreateFromFile(path))];
        var friend = isFriend ? $"[assembly: System.Runtime.CompilerServices.InternalsVisibleTo(\"{testName}\")]\n" : "";
        var productionProject = CSharpCompilation.Create("Production" + id, [CSharpSyntaxTree.ParseText(Usings + friend + production)], system, options);

        List<SyntaxTree> trees = [CSharpSyntaxTree.ParseText(Usings + "using Conjecture;\nusing static Conjecture.Strategy;\n" + test)];
        if (usesAttribute)
        {
            trees.Add(CSharpSyntaxTree.ParseText(PropertyTestAttribute));
        }

        var testProject = CSharpCompilation.Create(
            testName, trees, [.. system, MetadataReference.CreateFromFile(typeof(Strategy).Assembly.Location), productionProject.ToMetadataReference()], options);
        return (testProject, [.. productionProject.GetDiagnostics().Where(static d => d.Severity == DiagnosticSeverity.Error)]);
    }
}