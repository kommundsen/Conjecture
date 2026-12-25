// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Collections.Immutable;
using System.IO;
using System.Linq;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Conjecture.Generators.Tests;

public sealed class NestedTypeGeneratorTests
{
    // --- Primitive type map completeness ---

    [Fact]
    public void StringMember_EmitsGenStrings()
    {
        var text = GetGeneratedText(
            "using Conjecture; namespace MyApp; [GenerateStrategy] public partial record W(string Name);",
            "W.g.cs");
        Assert.Contains("Strategy.Strings()", text);
    }

    [Fact]
    public void BoolMember_EmitsGenBooleans()
    {
        var text = GetGeneratedText(
            "using Conjecture; namespace MyApp; [GenerateStrategy] public partial record W(bool Flag);",
            "W.g.cs");
        Assert.Contains("Strategy.Booleans()", text);
    }

    [Fact]
    public void LongMember_EmitsGenIntegersLong()
    {
        var text = GetGeneratedText(
            "using Conjecture; namespace MyApp; [GenerateStrategy] public partial record W(long Value);",
            "W.g.cs");
        Assert.Contains("Strategy.Integers<long>()", text);
    }

    [Fact]
    public void ByteMember_EmitsGenIntegersByte()
    {
        var text = GetGeneratedText(
            "using Conjecture; namespace MyApp; [GenerateStrategy] public partial record W(byte Value);",
            "W.g.cs");
        Assert.Contains("Strategy.Integers<byte>()", text);
    }

    [Fact]
    public void FloatMember_EmitsGenFloats()
    {
        var text = GetGeneratedText(
            "using Conjecture; namespace MyApp; [GenerateStrategy] public partial record W(float Value);",
            "W.g.cs");
        Assert.Contains("Strategy.Floats()", text);
    }

    [Fact]
    public void DoubleMember_EmitsGenDoubles()
    {
        var text = GetGeneratedText(
            "using Conjecture; namespace MyApp; [GenerateStrategy] public partial record W(double Value);",
            "W.g.cs");
        Assert.Contains("Strategy.Doubles()", text);
    }

    // --- List<T> ---

    [Fact]
    public void ListOfIntMember_EmitsGenListsWithInnerIntStrategy()
    {
        var text = GetGeneratedText(
            "using Conjecture; using System.Collections.Generic; namespace MyApp; [GenerateStrategy] public partial record W(List<int> Items);",
            "W.g.cs");
        Assert.Contains("Strategy.Lists(", text);
        Assert.Contains("Strategy.Integers<int>()", text);
    }

    // --- Enum ---

    [Fact]
    public void EnumMember_EmitsGenEnums()
    {
        var text = GetGeneratedText(
            "using Conjecture; namespace MyApp; public enum Color { Red, Green, Blue } [GenerateStrategy] public partial record W(Color C);",
            "W.g.cs");
        Assert.Contains("Strategy.Enums<", text);
        Assert.Contains("Color", text);
    }

    // --- Nullable<T> ---

    [Fact]
    public void NullableIntMember_EmitsGenNullableWithInnerIntStrategy()
    {
        var text = GetGeneratedText(
            "using Conjecture; namespace MyApp; [GenerateStrategy] public partial record W(int? Value);",
            "W.g.cs");
        Assert.Contains("StrategyExtensions.OrNull(", text);
        Assert.Contains("Strategy.Integers<int>()", text);
    }

    // --- Cross-type [GenerateStrategy] reference ---

    [Fact]
    public void MemberTypeIsGenerateStrategyAnnotated_EmitsProviderReference()
    {
        var source = """
            using Conjecture;
            namespace MyApp;
            [GenerateStrategy] public partial record Address(string Street);
            [GenerateStrategy] public partial record Person(Address Home);
            """;

        var text = GetGeneratedText(source, "Person.g.cs");
        Assert.Contains("AddressStrategyProvider", text);
        Assert.Contains(".Create()", text);
    }

    [Fact]
    public void MemberTypeIsGenerateStrategyAnnotated_OutputCompilationHasNoErrors()
    {
        var source = """
            using Conjecture;
            namespace MyApp;
            [GenerateStrategy] public partial record Address(string Street);
            [GenerateStrategy] public partial record Person(Address Home);
            """;

        (_, var output, _) = RunGenerator(source);
        var errors = output.GetDiagnostics()
            .Where(d => d.Severity == DiagnosticSeverity.Error);
        Assert.Empty(errors);
    }

    // --- Fully qualified naming ---

    [Fact]
    public void TypeInDeeplyNestedNamespace_GeneratedCodeUsesFullyQualifiedName()
    {
        var text = GetGeneratedText(
            "using Conjecture; namespace MyApp.Models.Domain; [GenerateStrategy] public partial record Point(int X);",
            "Point.g.cs");
        Assert.Contains("MyApp.Models.Domain.Point", text);
    }

    // --- CON202 unsupported member type ---

    [Fact]
    public void UnsupportedMemberType_EmitsCon202Diagnostic()
    {
        var source = """
            using Conjecture;
            namespace MyApp;
            public class Custom {}
            [GenerateStrategy] public partial record W(Custom Item);
            """;

        var diagnostics = GetGeneratorDiagnostics(source);
        Assert.Contains(diagnostics, d => d.Id == "CON202");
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
        var con202 = diagnostics.FirstOrDefault(d => d.Id == "CON202");
        Assert.NotNull(con202);
        Assert.Equal(DiagnosticSeverity.Warning, con202.Severity);
    }

    // --- helpers ---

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