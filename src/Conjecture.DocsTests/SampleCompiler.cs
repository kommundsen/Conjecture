// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Collections.Immutable;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;

using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Conjecture.DocsTests;

/// <summary>Compiles a sample as in a test project that uses Conjecture, with its analyzers and source generators.</summary>
internal static partial class SampleCompiler
{
    private const string GlobalUsings = """
        global using System;
        global using System.Collections.Generic;
        global using System.IO;
        global using System.Linq;
        global using System.Net.Http;
        global using System.Threading;
        global using System.Threading.Tasks;
        global using Conjecture;

        """;

    private static readonly CSharpParseOptions ParseOptions = new(LanguageVersion.Latest);

    private static readonly string[] References = File.ReadAllLines(Path.Combine(AppContext.BaseDirectory, "references.txt"));

    private static readonly Dictionary<TestFramework, Compilation> Projects = new()
    {
        [TestFramework.Xunit] = CreateProject("Xunit", ["Conjecture.NUnit", "Conjecture.MSTest", "nunit.", "MSTest.", "Microsoft.VisualStudio."]),
        [TestFramework.NUnit] = CreateProject("NUnit.Framework", ["Conjecture.Xunit.", "Conjecture.MSTest", "xunit.", "MSTest.", "Microsoft.VisualStudio."]),
        [TestFramework.MSTest] = CreateProject("Microsoft.VisualStudio.TestTools.UnitTesting", ["Conjecture.Xunit.", "Conjecture.NUnit", "xunit.", "nunit."]),
    };

    private static readonly ImmutableArray<ISourceGenerator> Generators =
    [
        .. CreateAll<IIncrementalGenerator>(Assembly.Load("Conjecture.Generators"))
            .Append(CreateRegexGenerator())
            .Select(GeneratorExtensions.AsSourceGenerator),
    ];

    private static readonly ImmutableArray<DiagnosticAnalyzer> Analyzers = [.. CreateAll<DiagnosticAnalyzer>(Assembly.Load("Conjecture.Analyzers"))];

    /// <summary>The assembly with the public API.</summary>
    public static IAssemblySymbol Core { get; } =
        Projects[TestFramework.Xunit].GetTypeByMetadataName("Conjecture.Strategy")!.ContainingAssembly;

    /// <summary>Returns what is wrong with the sample, one line for each problem.</summary>
    /// <param name="sample">The code to compile.</param>
    /// <param name="others">Code that the sample may need, most relevant first.</param>
    public static async Task<IReadOnlyList<string>> FindProblems(Sample sample, IReadOnlyList<Sample> others)
    {
        var compilation = Projects[sample.Framework ?? TestFramework.Xunit].AddSyntaxTrees(CreateTrees(sample, others));
        CSharpGeneratorDriver.Create(Generators, parseOptions: ParseOptions)
            .RunGeneratorsAndUpdateCompilation(compilation, out var generated, out var generatorDiagnostics, TestContext.Current.CancellationToken);
        var diagnostics = await generated.WithAnalyzers(Analyzers).GetAllDiagnosticsAsync(TestContext.Current.CancellationToken);

        var found = diagnostics.Concat(generatorDiagnostics)
            .Where(x => !x.IsSuppressed)
            .Select(x => (x.Id, x.Severity, Message: x.GetMessage(), Location: x.Location.GetMappedLineSpan()))
            .Select(x => (x.Id, x.Severity, x.Message, x.Location.Path, Line: x.Location.StartLinePosition.Line + 1))
            .Distinct()
            .ToList();
        var mentioned = sample.FindMentionedRules().ToList();

        var missing = mentioned
            .Where(rule => !found.Any(x => x.Id == rule.Rule && (rule.Line is null || x.Line == rule.Line)))
            .Select(rule => $"{sample.Path}({rule.Line ?? sample.Line}): the comment says {rule.Rule}, but the build doesn't report it");
        var unexpected = found
            .Where(x => IsProblem(x.Id, x.Severity) && !mentioned.Any(rule => rule.Rule == x.Id))
            .Select(x => $"{(x.Path.Length > 0 ? x.Path : sample.Path)}({(x.Path.Length > 0 ? x.Line : sample.Line)}): {x.Id}: {x.Message}");
        return [.. missing, .. unexpected];
    }

    private static bool IsProblem(string id, DiagnosticSeverity severity)
    {
        return severity == DiagnosticSeverity.Error
            || (severity == DiagnosticSeverity.Warning && (id.StartsWith("CON", StringComparison.Ordinal) || id is "CS0612" or "CS0618"));
    }

    private static IEnumerable<SyntaxTree> CreateTrees(Sample sample, IReadOnlyList<Sample> others)
    {
        var missing = sample.FindMissing(others);
        var usings = string.Concat(others
            .Where(x => x.Path != sample.Path || x.Line < sample.Line || missing.Any(y => y.Source == x))
            .SelectMany(x => x.Usings)
            .Distinct());

        yield return Parse(sample.AssemblyAttributes.Concat(sample.Members.Where(Sample.IsType).Select(sample.WithLine)));
        foreach (var (source, type) in missing.Where(x => Sample.IsType(x.Member)))
        {
            yield return Parse([source.WithLine(type)]);
        }

        // Property.Label and similar only work in a property.
        var isProperty = sample.Members.Any(x => Sample.IsStatement(x) && PropertyCall().IsMatch(x.ToString()));
        StringBuilder members = new("partial class Samples\n{\n");
        StringBuilder statements = new($"{(isProperty ? "[PropertyTest] " : "")}async Task Run()\n{{\n");
        var needed = missing.Where(x => !Sample.IsType(x.Member)).OrderBy(x => x.Source.Line).ThenBy(x => x.Member.SpanStart);
        foreach (var (source, member) in needed.Concat(sample.Members.Where(x => !Sample.IsType(x)).Select(x => (Source: sample, Member: x))))
        {
            (Sample.IsStatement(member) ? statements : members).Append(source.WithLine(member));
        }

        yield return Parse([members.Append(statements).Append("await Task.CompletedTask;\n}\n}\n").ToString()]);

        SyntaxTree Parse(IEnumerable<string> code)
        {
            return CSharpSyntaxTree.ParseText($"{string.Concat(sample.Usings)}{usings}{string.Concat(code)}", ParseOptions);
        }
    }

    private static CSharpCompilation CreateProject(string testNamespace, string[] otherFrameworks)
    {
        var references = References
            .Where(path => !otherFrameworks.Any(x => Path.GetFileName(path).StartsWith(x, StringComparison.OrdinalIgnoreCase)))
            .Select(path => MetadataReference.CreateFromFile(path));
        return CSharpCompilation.Create(
            "Samples",
            [CSharpSyntaxTree.ParseText($"{GlobalUsings}global using {testNamespace};", ParseOptions)],
            references,
            new(OutputKind.DynamicallyLinkedLibrary, allowUnsafe: true, nullableContextOptions: NullableContextOptions.Enable));
    }

    /// <summary>The SDK has the generator for <c>[GeneratedRegex]</c> next to the reference assemblies.</summary>
    private static IIncrementalGenerator CreateRegexGenerator()
    {
        var folder = Path.GetDirectoryName(References.Single(x => Path.GetFileName(x) == "System.Runtime.dll"))!;
        var assembly = Assembly.LoadFrom(Path.Combine(folder, "../../analyzers/dotnet/cs/System.Text.RegularExpressions.Generator.dll"));
        return (IIncrementalGenerator)assembly.CreateInstance("System.Text.RegularExpressions.Generator.RegexGenerator")!;
    }

    private static IEnumerable<T> CreateAll<T>(Assembly assembly)
    {
        return assembly.GetTypes()
            .Where(type => type.IsAssignableTo(typeof(T)) && !type.IsAbstract)
            .Select(type => (T)Activator.CreateInstance(type, nonPublic: true)!);
    }

    [GeneratedRegex(@"\bProperty\.(Assume|Label|Maximize|Minimize)\(")]
    private static partial Regex PropertyCall();
}