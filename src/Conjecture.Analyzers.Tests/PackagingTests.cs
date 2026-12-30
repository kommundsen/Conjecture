// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Reflection;
using System.Xml.Linq;

namespace Conjecture.Analyzers.Tests;

public sealed class PackagingTests
{
    // test assembly lives at bin/Debug/net10.0; src/ is four levels up
    private static readonly string SrcDir = Path.GetFullPath(
        Path.Combine(Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location)!, "..", "..", "..", ".."));

    private static string AnalyzersCsproj()
    {
        return Path.Combine(SrcDir, "Conjecture.Analyzers", "Conjecture.Analyzers.csproj");
    }

    private static string AdapterCsproj(string projectName)
    {
        return Path.Combine(SrcDir, projectName, $"{projectName}.csproj");
    }

    private static XDocument LoadCsproj(string path)
    {
        Assert.True(File.Exists(path), $"csproj not found: {path}");
        return XDocument.Load(path);
    }

    private static string? GetProperty(XDocument doc, string propertyName)
    {
        return doc.Descendants(propertyName).FirstOrDefault()?.Value;
    }

    [Fact]
    public void AnalyzersCsproj_TargetsNetstandard20()
    {
        var doc = LoadCsproj(AnalyzersCsproj());

        var tfm = GetProperty(doc, "TargetFramework");

        Assert.Equal("netstandard2.0", tfm);
    }

    [Fact]
    public void AnalyzersCsproj_IsRoslynComponentTrue()
    {
        var doc = LoadCsproj(AnalyzersCsproj());

        var value = GetProperty(doc, "IsRoslynComponent");

        Assert.Equal("true", value, ignoreCase: true);
    }

    [Fact]
    public void AnalyzersCsproj_IncludeBuildOutputFalse()
    {
        var doc = LoadCsproj(AnalyzersCsproj());

        var value = GetProperty(doc, "IncludeBuildOutput");

        Assert.Equal("false", value, ignoreCase: true);
    }

    [Theory]
    [InlineData("Conjecture.Xunit.V3")]
    [InlineData("Conjecture.NUnit")]
    [InlineData("Conjecture.MSTest")]
    public void AdapterProject_DoesNotReferenceAnalyzersWithoutPrivateAssets(string projectName)
    {
        var doc = LoadCsproj(AdapterCsproj(projectName));

        // Any ProjectReference to Conjecture.Analyzers must have PrivateAssets="all"
        var analyzerRefs = doc
            .Descendants("ProjectReference")
            .Where(e => (string?)e.Attribute("Include") is string inc &&
                        inc.Contains("Conjecture.Analyzers"));

        foreach (var refEl in analyzerRefs)
        {
            var privateAssets = (string?)refEl.Attribute("PrivateAssets")
                ?? refEl.Element("PrivateAssets")?.Value;
            Assert.Equal("all", privateAssets, ignoreCase: true);
        }
    }
}