// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Text.RegularExpressions;

namespace Conjecture.DocsTests;

/// <summary>A page of the docs, with its C# samples.</summary>
/// <param name="Path">Relative to the root of the repository.</param>
internal sealed partial record DocsPage(string Path, IReadOnlyList<CodeBlock> Blocks)
{
    private static readonly string Root = FindRoot();

    /// <summary>What the samples of the page leave out, such as a type that the text only mentions.</summary>
    public string ContextPath =>
        $"src/Conjecture.DocsTests/Context/{System.IO.Path.ChangeExtension(Path.Replace("docs/site/", "").Replace("articles/", ""), ".cs")}";

    public static IEnumerable<string> FindAll()
    {
        return Directory.EnumerateFiles(Absolute("docs/site"), "*.md", SearchOption.AllDirectories)
            .Concat(Directory.EnumerateFiles(Absolute("src"), "README.md", SearchOption.AllDirectories))
            .Concat(Directory.EnumerateFiles(Absolute("src/Shared/skills"), "*.md", SearchOption.AllDirectories))
            .Append(Absolute("README.md"))
            .Select(path => System.IO.Path.GetRelativePath(Root, path).Replace('\\', '/'))
            .Where(path => !path.Contains("/_site/") && !path.Contains("/bin/") && !path.StartsWith("docs/site/api/", StringComparison.Ordinal))
            .Where(path => Load(path).Blocks.Count > 0)
            .Order(StringComparer.Ordinal);
    }

    public static IEnumerable<string> FindContexts()
    {
        return Directory.EnumerateFiles(Absolute("src/Conjecture.DocsTests/Context"), "*.cs", SearchOption.AllDirectories)
            .Select(path => System.IO.Path.GetRelativePath(Root, path).Replace('\\', '/'));
    }

    public static DocsPage Load(string path)
    {
        return new(path, [.. FindBlocks(File.ReadAllLines(Absolute(path)))]);
    }

    public static string ReadText(string path)
    {
        return File.ReadAllText(Absolute(path));
    }

    public string? ReadContext()
    {
        var path = Absolute(ContextPath);
        return File.Exists(path) ? File.ReadAllText(path) : null;
    }

    internal static IEnumerable<CodeBlock> FindBlocks(IReadOnlyList<string> lines)
    {
        var tab = "";
        var comment = "";
        for (var i = 0; i < lines.Count; i++)
        {
            var line = lines[i].Trim();
            if (line.StartsWith("```", StringComparison.Ordinal))
            {
                var start = i + 1;
                do
                {
                    i++;
                }
                while (i < lines.Count && lines[i].Trim() != "```");

                if (line is "```csharp" or "```cs" or "```c#")
                {
                    var code = string.Join('\n', lines.Skip(start).Take(i - start));
                    yield return new(start + 1, code, FindFramework(comment, code, tab), NotCompiled().IsMatch(comment));
                }
            }

            tab = Tab().Match(line) is { Success: true } match ? match.Groups[1].Value : line == "***" ? "" : tab;
            comment = line.Length > 0 ? line : comment;
        }
    }

    private static TestFramework? FindFramework(string comment, string code, string tab)
    {
        return code.Contains("using NUnit.Framework;") || tab == "nunit" ? TestFramework.NUnit
            : code.Contains("using Microsoft.VisualStudio.TestTools.UnitTesting;") || tab == "mstest" || comment == "<!-- sample: MSTest -->" ? TestFramework.MSTest
            : tab == "xunit-v3" ? TestFramework.Xunit
            : null;
    }

    private static string Absolute(string path)
    {
        return System.IO.Path.Combine(Root, path);
    }

    private static string FindRoot()
    {
        var folder = AppContext.BaseDirectory;
        while (!File.Exists(System.IO.Path.Combine(folder, "src", "Conjecture.slnx")))
        {
            folder = System.IO.Path.GetDirectoryName(folder) ?? throw new InvalidOperationException("The tests must run inside the repository.");
        }

        return folder;
    }

    [GeneratedRegex(@"^#+ \[.*\]\(#tab/([\w-]+)\)$")]
    private static partial Regex Tab();

    // The reason is required.
    [GeneratedRegex(@"^<!-- sample: not compiled, \w.* -->$")]
    private static partial Regex NotCompiled();
}

/// <param name="Line">The line of the page where the code starts, counted from 1.</param>
/// <param name="Code">The C# code.</param>
/// <param name="Framework">The test framework that the code is for, or <see langword="null"/> for any.</param>
/// <param name="IsSkipped">Whether a comment above the code says that it isn't compiled.</param>
internal sealed record CodeBlock(int Line, string Code, TestFramework? Framework, bool IsSkipped);

internal enum TestFramework
{
    Xunit,
    NUnit,
    MSTest,
}