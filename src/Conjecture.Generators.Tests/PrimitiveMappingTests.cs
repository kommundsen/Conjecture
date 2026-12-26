// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Collections.Immutable;
using System.IO;
using System.Linq;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Conjecture.Generators.Tests;

public sealed class PrimitiveMappingTests
{
    [Fact]
    public void Record_WithGuidProperty_EmitsGuids()
    {
        var text = GetGeneratedText(
            "using Conjecture; namespace MyApp; [GenerateStrategy] public partial record Order(System.Guid Id);",
            "Order.g.cs");

        Assert.Contains("Strategy.Guids()", text);
    }

    [Fact]
    public void Record_WithDecimalProperty_EmitsDecimals()
    {
        var text = GetGeneratedText(
            "using Conjecture; namespace MyApp; [GenerateStrategy] public partial record Invoice(decimal Total);",
            "Invoice.g.cs");

        Assert.Contains("Strategy.Decimals()", text);
    }

    [Fact]
    public void Record_WithDateOnlyProperty_EmitsDateOnlyValues()
    {
        var text = GetGeneratedText(
            "using Conjecture; namespace MyApp; [GenerateStrategy] public partial record Event(System.DateOnly PlacedOn);",
            "Event.g.cs");

        Assert.Contains("Strategy.DateOnlyValues()", text);
    }

    [Fact]
    public void Record_WithListOfStringProperty_EmitsListsOfStrings()
    {
        var text = GetGeneratedText(
            "using Conjecture; using System.Collections.Generic; namespace MyApp; [GenerateStrategy] public partial record Tags(List<string> Items);",
            "Tags.g.cs");

        Assert.Contains("Strategy.Lists(", text);
        Assert.Contains("Strategy.Strings()", text);
    }

    [Fact]
    public void Record_WithDictionaryProperty_EmitsDictionaries()
    {
        var text = GetGeneratedText(
            "using Conjecture; using System.Collections.Generic; namespace MyApp; [GenerateStrategy] public partial record Lookup(IReadOnlyDictionary<string, int> Map);",
            "Lookup.g.cs");

        Assert.Contains("Strategy.Dictionaries(", text);
        Assert.Contains("Strategy.Strings()", text);
        Assert.Contains("Strategy.Integers<int>()", text);
    }

    [Fact]
    public void Record_WithImmutableArrayOfGuidProperty_EmitsImmutableArrayStrategy()
    {
        var text = GetGeneratedText(
            "using Conjecture; using System.Collections.Immutable; namespace MyApp; [GenerateStrategy] public partial record Batch(ImmutableArray<System.Guid> Ids);",
            "Batch.g.cs");

        Assert.Contains("ImmutableArray", text);
        Assert.Contains("Strategy.Guids()", text);
    }

    [Fact]
    public void Record_WithValueTupleProperty_EmitsTuples()
    {
        var text = GetGeneratedText(
            "using Conjecture; namespace MyApp; [GenerateStrategy] public partial record Pair((int, string) Value);",
            "Pair.g.cs");

        Assert.Contains("Strategy.Tuples(", text);
    }

    [Fact]
    public void Record_WithUnknownCollectionType_EmitsCon202Diagnostic()
    {
        var diagnostics = GetGeneratorDiagnostics(
            "using Conjecture; using System.Collections.ObjectModel; namespace MyApp; [GenerateStrategy] public partial record Bag(ObservableCollection<int> Items);");

        Assert.Contains(diagnostics, d => d.Id == "CON202");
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
                MetadataReference.CreateFromFile(Path.Combine(runtimeDir, "System.Collections.dll")),
                MetadataReference.CreateFromFile(Path.Combine(runtimeDir, "System.Collections.Immutable.dll")),
                MetadataReference.CreateFromFile(Path.Combine(runtimeDir, "System.ObjectModel.dll")),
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