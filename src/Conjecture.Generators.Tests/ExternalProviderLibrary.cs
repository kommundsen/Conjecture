// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.IO;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace Conjecture.Generators.Tests;

/// <summary>A library that isn't part of Conjecture and provides a strategy for <c>TimeProvider</c>.</summary>
internal static class ExternalProviderLibrary
{
    internal static MetadataReference Reference { get; } = Compile("""
        using System;
        using Conjecture;
        namespace Acme;
        [GenerateStrategy]
        public sealed class TimeProviderStrategyProvider : IStrategyProvider<TimeProvider>
        {
            public Strategy<TimeProvider> Create() { return Strategy.Constant(TimeProvider.System); }
        }
        """);

    private static PortableExecutableReference Compile(string source)
    {
        var runtimeDir = Path.GetDirectoryName(typeof(object).Assembly.Location)!;
        var compilation = CSharpCompilation.Create(
            assemblyName: "Acme",
            syntaxTrees: [CSharpSyntaxTree.ParseText(source)],
            references:
            [
                MetadataReference.CreateFromFile(typeof(object).Assembly.Location),
                MetadataReference.CreateFromFile(Path.Combine(runtimeDir, "System.Runtime.dll")),
                MetadataReference.CreateFromFile(typeof(GenerateStrategyAttribute).Assembly.Location),
            ],
            options: new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
        using MemoryStream stream = new();
        var result = compilation.Emit(stream);
        Assert.True(result.Success, string.Join('\n', result.Diagnostics));
        return MetadataReference.CreateFromImage(stream.ToArray());
    }
}
