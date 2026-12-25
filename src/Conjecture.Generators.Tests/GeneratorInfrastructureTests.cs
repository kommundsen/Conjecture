// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using Conjecture.Generators;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Conjecture.Generators.Tests;

public sealed class GeneratorInfrastructureTests
{
    [Fact]
    public void StrategyProviderGenerator_ImplementsIIncrementalGenerator()
    {
        StrategyProviderGenerator generator = new();
        Assert.IsAssignableFrom<IIncrementalGenerator>(generator);
    }

    [Fact]
    public void StrategyProviderGenerator_EmptyCompilation_ProducesNoGeneratedSource()
    {
        var compilation = CreateEmptyCompilation();
        GeneratorDriver driver = CSharpGeneratorDriver.Create(new StrategyProviderGenerator());

        var result = driver.RunGenerators(compilation).GetRunResult();

        Assert.Empty(result.GeneratedTrees);
    }

    [Fact]
    public void StrategyProviderGenerator_EmptyCompilation_DoesNotThrow()
    {
        var compilation = CreateEmptyCompilation();
        GeneratorDriver driver = CSharpGeneratorDriver.Create(new StrategyProviderGenerator());

        var exception = Record.Exception(() => driver.RunGenerators(compilation));

        Assert.Null(exception);
    }

    private static CSharpCompilation CreateEmptyCompilation() =>
        CSharpCompilation.Create(
            assemblyName: "TestAssembly",
            syntaxTrees: [],
            references: [MetadataReference.CreateFromFile(typeof(object).Assembly.Location)],
            options: new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
}