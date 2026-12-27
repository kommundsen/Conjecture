// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Reflection;
using System.Reflection.Metadata;
using System.Runtime.CompilerServices;

using Conjecture.Generators;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Conjecture.Playground;

/// <summary>Compiles the code in the editor, including Conjecture's source generators.</summary>
internal static class PlaygroundCompiler
{
    private const string Usings = """
        global using System;
        global using System.Collections.Generic;
        global using System.Linq;
        global using System.Threading;
        global using System.Threading.Tasks;
        global using Conjecture;
        global using Xunit;
        """;

    private static readonly CSharpParseOptions ParseOptions = new(LanguageVersion.Latest);
    private static readonly Lazy<IReadOnlyList<MetadataReference>> References = new(LoadReferences);

    internal static (Assembly? Assembly, IReadOnlyList<CompileError> Errors) Compile(string source)
    {
        var code = CSharpSyntaxTree.ParseText(source, ParseOptions, "Playground.cs");
        var usings = CSharpSyntaxTree.ParseText(Usings, ParseOptions, "Usings.cs");
        var compilation = CSharpCompilation.Create(
            $"Playground{Guid.NewGuid():N}",
            [code, usings],
            References.Value,
            new(OutputKind.DynamicallyLinkedLibrary,
                nullableContextOptions: NullableContextOptions.Enable,
                optimizationLevel: OptimizationLevel.Release,
                concurrentBuild: false));

        CSharpGeneratorDriver
            .Create(
                [
                    new GenerateForGenerator().AsSourceGenerator(),
                    new StrategyProviderGenerator().AsSourceGenerator(),
                    new PropertyStrategyRegistryGenerator().AsSourceGenerator(),
                ],
                parseOptions: ParseOptions)
            .RunGeneratorsAndUpdateCompilation(compilation, out var generated, out var generatorDiagnostics);

        using MemoryStream image = new();
        var emitted = generated.Emit(image);
        var errors = generatorDiagnostics.Concat(emitted.Diagnostics)
            .Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error)
            .Select(ToError)
            .ToList();
        if (errors.Count > 0)
        {
            return (null, errors);
        }

        var assembly = Assembly.Load(image.ToArray());

        // Generated strategies register themselves in module initializers.
        RuntimeHelpers.RunModuleConstructor(assembly.ManifestModule.ModuleHandle);
        return (assembly, []);
    }

    private static CompileError ToError(Diagnostic diagnostic)
    {
        var start = diagnostic.Location.GetLineSpan().StartLinePosition;
        return new(start.Line + 1, start.Character + 1, diagnostic.Id, diagnostic.GetMessage());
    }

    // The runtime already has these assemblies in memory, so the compiler needs no extra download.
    private static unsafe List<MetadataReference> LoadReferences()
    {
        var names = typeof(PlaygroundCompiler).Assembly
            .GetCustomAttributes<AssemblyMetadataAttribute>()
            .Single(attribute => attribute.Key == "PlaygroundLibraries")
            .Value!.Split(';');
        List<MetadataReference> references = [];
        foreach (var name in names)
        {
            if (!Assembly.Load(name).TryGetRawMetadata(out var blob, out var length))
            {
                throw new InvalidOperationException($"Can't read the metadata of {name}.");
            }

            var module = ModuleMetadata.CreateFromMetadata((nint)blob, length);
            references.Add(AssemblyMetadata.Create(module).GetReference());
        }

        return references;
    }
}
