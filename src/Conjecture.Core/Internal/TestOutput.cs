// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Diagnostics.CodeAnalysis;
using System.Reflection;

using Microsoft.Extensions.Logging;

namespace Conjecture.Internal;

/// <summary>Finds the output of the running test, for a <see cref="Property"/> in a normal test.</summary>
/// <remarks>Uses reflection, because <see cref="Property"/> also runs in tests that don't use an adapter.</remarks>
internal static class TestOutput
{
    /// <summary>The class with the current test in each framework, and the property of that with the output, if it isn't the class itself.</summary>
    private static readonly (string Assembly, string Type, string Current, string? Output)[] Frameworks =
    [
        ("xunit.v3.core", "Xunit.TestContext", "Current", "TestOutputHelper"),
        ("nunit.framework", "NUnit.Framework.TestContext", "Out", null),
    ];

    private static readonly Lazy<Func<Action<string>?>[]> Finders = new(static () => [.. Frameworks.Select(static f => Bind(f.Assembly, f.Type, f.Current, f.Output)).OfType<Func<Action<string>?>>()]);

    /// <summary>MSTest has no public way to find the running test, but captures what a test writes to the console.</summary>
    private static readonly Lazy<bool> IsMSTest = new(static () => FindAssembly("MSTest.TestFramework") is not null);

    /// <summary>Returns a logger for the running test, or one that writes nothing when there is none.</summary>
    internal static ILogger CreateLogger()
    {
        return TestOutputLogger.FromWriteLine(
            Finders.Value.Select(static find => find()).FirstOrDefault(static write => write is not null)
            ?? (IsMSTest.Value ? Console.WriteLine : null));
    }

    private static Assembly? FindAssembly(string name)
    {
        return AppDomain.CurrentDomain.GetAssemblies().FirstOrDefault(assembly => assembly.GetName().Name == name);
    }

    [UnconditionalSuppressMessage("Trimming", "IL2026", Justification = "Without these members, nothing is written.")]
    [UnconditionalSuppressMessage("Trimming", "IL2075", Justification = "Without these members, nothing is written.")]
    private static Func<Action<string>?>? Bind(string assembly, string type, string current, string? output)
    {
        var currentProperty = FindAssembly(assembly)?.GetType(type)?.GetProperty(current, BindingFlags.Public | BindingFlags.Static);
        var outputProperty = output is null ? null : currentProperty?.PropertyType.GetProperty(output);
        var writeLine = (outputProperty ?? currentProperty)?.PropertyType.GetMethod("WriteLine", [typeof(string)]);
        return writeLine is null || (output is not null && outputProperty is null)
            ? null
            : () => currentProperty!.GetValue(null) is { } found && (outputProperty is null ? found : outputProperty.GetValue(found)) is { } target
                ? writeLine.CreateDelegate<Action<string>>(target)
                : null;
    }
}
