// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

namespace Conjecture.DocsTests;

public sealed class SampleCheckerTests
{
    [Fact]
    public async Task FindProblems_WrongCode_ReportsTheLineOfThePage()
    {
        var problem = Assert.Single(await FindProblems("""
            Text.

            ```csharp
            Strategy<int> ages = Strategy.Integers<int>(0, 120);
            Strategy<int> wrong = ages.Shuffle();
            ```
            """));

        Assert.StartsWith("page.md(5): CS1061:", problem);
    }

    [Fact]
    public async Task FindProblems_SyntaxError_IsReported()
    {
        Assert.Contains(await FindProblems("""
            ```csharp
            Strategy.Booleans()
            ```
            """), x => x.StartsWith("page.md(2): CS1002:", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("Strategy<int> ages = Strategy.Integers<int>(0, 120);  // CON101", "the comment says CON101")]
    [InlineData("Strategy<int> fives = Strategy.Integers<int>().Where(x => x == 5);", "CON101:")]
    [InlineData("Strategy<int> fives = Strategy.Integers<int>().Where(x => x == 5);  // CON101", null)]
    public async Task FindProblems_AnalyzerRules_MustMatchTheComments(string code, string? expected)
    {
        var problems = await FindProblems($"```csharp\n{code}\n```");

        if (expected is null)
        {
            Assert.Empty(problems);
        }
        else
        {
            Assert.StartsWith($"page.md(2): {expected}", Assert.Single(problems));
        }
    }

    [Theory]
    [InlineData("Strategy<bool> Strategy.Booleans()", true)]
    [InlineData("Strategy<TimeOnly> NearNoon()", true)]
    [InlineData("Strategy<bool> Strategy.Bools()", false)]
    [InlineData("Strategy<string> Strategy.VersionStrings(int maxMajor = 9, int maxMinor = 9, int maxPatch = 8)", false)]
    [InlineData("public enum IPAddressKind { IPv4 = 1, IPv6 = 2 }", false)]
    public async Task FindProblems_Signature_MustBeInTheApi(string signature, bool isRight)
    {
        Assert.Equal(isRight, (await FindProblems($"```csharp\n{signature}\n```")).Count == 0);
    }

    [Fact]
    public async Task FindProblems_TypeFromAnEarlierBlock_IsFound()
    {
        Assert.Empty(await FindProblems("""
            ```csharp
            public record Person(string Name);
            ```

            ```csharp
            Strategy<Person> people = Strategy.Strings().Select(x => new Person(x));
            ```
            """));
    }

    [Fact]
    public async Task FindProblems_TwoVersionsInABlock_AreCompiledApart()
    {
        Assert.Empty(await FindProblems("""
            ```csharp
            var x = Strategy.Booleans();

            // Better:
            var x = Strategy.Constant(true);
            ```
            """));
    }

    [Theory]
    [InlineData("<!-- sample: not compiled, it needs a newer compiler -->", 0)]
    [InlineData("<!-- sample: not compiled -->", 1)]
    public async Task FindProblems_NotCompiled_NeedsAReason(string comment, int problems)
    {
        Assert.Equal(problems, (await FindProblems($"{comment}\n```csharp\nint x = \"\";\n```")).Count);
    }

    [Fact]
    public async Task FindProblems_Tab_ChoosesTheTestFramework()
    {
        Assert.Empty(await FindProblems("""
            # [NUnit](#tab/nunit)

            ```csharp
            Assert.That(1, Is.EqualTo(1));
            ```

            # [MSTest](#tab/mstest)

            ```csharp
            Assert.AreEqual(1, 1);
            ```

            ***

            ```csharp
            Assert.Equal(1, 1);
            ```
            """));
    }

    private static Task<IReadOnlyList<string>> FindProblems(string markdown)
    {
        return SampleChecker.FindProblems(new("page.md", [.. DocsPage.FindBlocks(markdown.Split('\n'))]));
    }
}