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

    /// <summary>
    /// What shows a warning in each framework. <c>dotnet test</c> with VSTest shows all three, and so does a test project that runs as a
    /// program.
    /// </summary>
    private static readonly Lazy<Func<Action<string>?>[]> Warners = new(static () =>
        [.. new[] { BindXunitWarning(), BindNUnitWarning(), BindMSTestWarning() }.OfType<Func<Action<string>?>>()]);

    /// <summary>MSTest has no public way to find the running test, but captures what a test writes to the console.</summary>
    private static readonly Lazy<bool> IsMSTest = new(static () => FindAssembly("MSTest.TestFramework") is not null);

    /// <summary>Returns a logger for the running test, or one that writes nothing when there is none.</summary>
    internal static ILogger CreateLogger()
    {
        return TestOutputLogger.FromWriteLine(
            Finders.Value.Select(static find => find()).FirstOrDefault(static write => write is not null)
            ?? (IsMSTest.Value ? Console.WriteLine : null));
    }

    /// <summary>
    /// Returns what shows a warning also when the running test passes, or <see langword="null"/> if its framework can't. The output of a
    /// test that passes is hidden by default.
    /// </summary>
    internal static Action<string>? FindWarning()
    {
        return Warners.Value.Select(static find => find()).FirstOrDefault(static show => show is not null);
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

    [UnconditionalSuppressMessage("Trimming", "IL2026", Justification = "Without these members, nothing is shown.")]
    [UnconditionalSuppressMessage("Trimming", "IL2075", Justification = "Without these members, nothing is shown.")]
    private static Func<Action<string>?>? BindXunitWarning()
    {
        var current = FindAssembly("xunit.v3.core")?.GetType("Xunit.TestContext")?.GetProperty("Current", BindingFlags.Public | BindingFlags.Static);
        var test = current?.PropertyType.GetProperty("Test");
        var addWarning = current?.PropertyType.GetMethod("AddWarning", [typeof(string)]);
        return test is null || addWarning is null
            ? null
            : () => current!.GetValue(null) is { } context && test.GetValue(context) is not null ? addWarning.CreateDelegate<Action<string>>(context) : null;
    }

    [UnconditionalSuppressMessage("Trimming", "IL2026", Justification = "Without these members, nothing is shown.")]
    [UnconditionalSuppressMessage("Trimming", "IL2075", Justification = "Without these members, nothing is shown.")]
    private static Func<Action<string>?>? BindNUnitWarning()
    {
        // Its adapter for VSTest shows this as a warning, and TestContext.Progress not at all.
        var error = FindAssembly("nunit.framework")?.GetType("NUnit.Framework.TestContext")?.GetField("Error", BindingFlags.Public | BindingFlags.Static);
        return error is null ? null : () => error.GetValue(null) is TextWriter writer ? writer.WriteLine : null;
    }

    [UnconditionalSuppressMessage("Trimming", "IL2026", Justification = "Without these members, nothing is shown.")]
    [UnconditionalSuppressMessage("Trimming", "IL2075", Justification = "Without these members, nothing is shown.")]
    private static Func<Action<string>?>? BindMSTestWarning()
    {
        // MSTest marks this property as experimental, so it can be missing in another version.
        var current = FindAssembly("MSTest.TestFramework.Extensions")?.GetType("Microsoft.VisualStudio.TestTools.UnitTesting.TestContext")
            ?.GetProperty("Current", BindingFlags.Public | BindingFlags.Static);
        var display = current?.PropertyType.GetMethods().FirstOrDefault(static method => method.Name == "DisplayMessage"
            && method.GetParameters() is [{ ParameterType.IsEnum: true }, { ParameterType: var text }] && text == typeof(string));
        return display is null || !Enum.TryParse(display.GetParameters()[0].ParameterType, "Warning", out var warning)
            ? null
            : () => current!.GetValue(null) is { } context ? text => display.Invoke(context, [warning, text]) : null;
    }
}