// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

namespace Conjecture.DocsTests;

/// <summary>Compiles the C# samples of the docs, the READMEs and the skills. README.md in this folder says how.</summary>
public sealed class DocsPageTests
{
    public static TheoryData<string> Pages => [.. DocsPage.FindAll()];

    [Theory]
    [MemberData(nameof(Pages))]
    public async Task Samples_Compile(string path)
    {
        var problems = await SampleChecker.FindProblems(DocsPage.Load(path));

        Assert.True(problems.Count == 0, string.Join('\n', problems));
    }

    [Fact]
    public void Contexts_BelongToAPage()
    {
        var expected = DocsPage.FindAll().Select(path => DocsPage.Load(path).ContextPath);

        Assert.Empty(DocsPage.FindContexts().Except(expected));
    }
}