// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using System.Text.RegularExpressions;

namespace Conjecture.Internal;

/// <summary>Decides where the example database keeps the example of a test (ADR-0068).</summary>
internal static partial class ExampleLocator
{
    private const string DefaultFolder = ".conjecture/examples/";
    private const BindingFlags AllMethods =
        BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance | BindingFlags.Static | BindingFlags.FlattenHierarchy;

    /// <summary>
    /// Without a <paramref name="databasePath"/>, examples go next to the source file: <c>StackTests.Push_then_pop.conjecture.txt</c>.
    /// With one, or without a source file, they get a folder per class: <c>MyApp.Tests.StackTests/Push_then_pop-1a2b3c4d.conjecture.txt</c>.
    /// </summary>
    [RequiresUnreferencedCode("Looks for overloads of the test method.")]
    internal static (string Folder, string TestId) Locate(MethodInfo testMethod, string? sourceFile, string? databasePath)
    {
        // For an inherited test, the class that runs.
        var testClass = (testMethod.ReflectedType ?? testMethod.DeclaringType)!;
        if (databasePath is null && FindSourceFile(sourceFile, testClass.Assembly.Location) is { } file)
        {
            return (Path.GetDirectoryName(file)!, NameNextTo(file, testMethod, testClass));
        }

        return (
            InProjectFolder(testClass, databasePath ?? DefaultFolder),
            $"{ToFileName(testClass.ToString(), 100)}/{ToFileName(testMethod.Name, 60)}-{Hash(testMethod, testClass)}");
    }

    /// <summary>The source file, also if the build replaced the start of its path with <c>/_/</c>, as CI builds do.</summary>
    internal static string? FindSourceFile(string? sourceFile, string assemblyPath)
    {
        if (string.IsNullOrEmpty(sourceFile))
        {
            return null;
        }

        if (MappedRoot().Match(sourceFile) is not { Success: true } root)
        {
            return File.Exists(sourceFile) ? sourceFile : null;
        }

        var relativePath = sourceFile[root.Length..].Replace('\\', '/');
        return FoldersAbove(assemblyPath)
            .Select(folder => Path.Combine(folder, relativePath))
            .FirstOrDefault(File.Exists);
    }

    /// <summary>Makes a relative path from the settings start at the project folder of the tests.</summary>
    internal static string InProjectFolder(Type testClass, string path)
    {
        return Path.Combine(FindProjectFolder(testClass.Assembly.Location), path);
    }

    /// <summary>The nearest folder above a test assembly that has a project file, or else the working directory.</summary>
    internal static string FindProjectFolder(string assemblyPath)
    {
        EnumerationOptions options = new() { IgnoreInaccessible = true };
        return FoldersAbove(assemblyPath).FirstOrDefault(HasProject) ?? Directory.GetCurrentDirectory();

        bool HasProject(string folder)
        {
            return Directory.EnumerateFiles(folder, "*proj", options)
                .Any(file => Path.GetExtension(file) is ".csproj" or ".fsproj" or ".vbproj");
        }
    }

    private static IEnumerable<string> FoldersAbove(string path)
    {
        for (var folder = Path.GetDirectoryName(path); !string.IsNullOrEmpty(folder); folder = Path.GetDirectoryName(folder))
        {
            yield return folder;
        }
    }

    [RequiresUnreferencedCode("Looks for overloads of the test method.")]
    private static string NameNextTo(string sourceFile, MethodInfo testMethod, Type testClass)
    {
        // Conjecture.Core.targets nests the file by the part before the first dot.
        var sourceName = Path.GetFileName(sourceFile).Split('.')[0];
        var className = testClass.ToString();
        className = testClass.Namespace is { } ns ? className[(ns.Length + 1)..] : className;
        var methodName = ToFileName(testMethod.Name, 60);
        var isUnique = className == sourceName
            && methodName == testMethod.Name
            && testClass.GetMethods(AllMethods).Count(m => m.Name.Equals(methodName, StringComparison.OrdinalIgnoreCase)) == 1;

        var name = className == sourceName ? $"{sourceName}.{methodName}" : $"{sourceName}.{ToFileName(className, 60)}.{methodName}";
        return isUnique ? name : $"{name}-{Hash(testMethod, testClass)}";
    }

    // ToString() has no assembly versions, unlike FullName.
    private static string Hash(MethodInfo testMethod, Type testClass)
    {
        var parameterTypes = string.Join(',', testMethod.GetParameters().Select(p => p.ParameterType));
        return TestIdHasher.Hash($"{testClass}.{testMethod.Name}({parameterTypes})")[..8];
    }

    private static string ToFileName(string name, int maxLength)
    {
        return string.Concat(name.TakeLast(maxLength).Select(c => char.IsLetterOrDigit(c) || c == '.' ? c : '_'));
    }

    [GeneratedRegex(@"^/_\d*/")]
    private static partial Regex MappedRoot();
}