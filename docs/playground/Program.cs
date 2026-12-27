// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Reflection;
using System.Runtime.InteropServices.JavaScript;
using System.Runtime.Versioning;
using System.Text.Json;

[assembly: SupportedOSPlatform("browser")]

namespace Conjecture.Playground;

/// <summary>What JavaScript can call. The results are JSON.</summary>
internal static partial class Program
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private static List<MethodInfo> properties = [];

    // The runtime stays alive after this, and waits for calls.
    private static void Main()
    {
    }

    /// <summary>Compiles the code. Returns the errors, or the names of the properties to run.</summary>
    [JSExport]
    internal static Task<string> Compile(string source)
    {
        return RunInBackground(() =>
        {
            var (assembly, errors) = PlaygroundCompiler.Compile(source);
            properties = assembly is null ? [] : PropertyRunner.Find(assembly);
            CompileResult result = new(errors, [.. properties.Select(property => property.Name)]);
            return Task.FromResult(JsonSerializer.Serialize(result, Json));
        });
    }

    /// <summary>Runs one of the properties that <see cref="Compile"/> found.</summary>
    [JSExport]
    internal static Task<string> RunProperty(int index)
    {
        return RunInBackground(async () => JsonSerializer.Serialize(await PropertyRunner.Run(properties[index]), Json));
    }

    private static Task<string> RunInBackground(Func<Task<string>> work)
    {
#if THREADS
        // The thread that handles calls from JavaScript shouldn't block, and code with threads usually waits for them.
        return Task.Run(work);
#else
        return work();
#endif
    }
}
