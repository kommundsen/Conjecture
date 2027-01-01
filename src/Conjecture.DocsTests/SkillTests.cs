// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Text.RegularExpressions;

namespace Conjecture.DocsTests;

/// <summary>Checks the skills for coding agents that the packages for test frameworks contain. Their samples are in <see cref="DocsPageTests"/>.</summary>
public sealed partial class SkillTests
{
    public static TheoryData<string> Skills => [.. DocsPage.FindAll().Where(path => path.EndsWith("/SKILL.md", StringComparison.Ordinal))];

    /// <summary>An agent ignores a skill that breaks the format of agentskills.io, without an error.</summary>
    [Theory]
    [MemberData(nameof(Skills))]
    public void Header_FollowsTheFormat(string path)
    {
        var header = Header().Match(DocsPage.ReadText(path));

        Assert.True(header.Success, "The file must start with a name and a folded description.");
        var name = header.Groups["name"].Value;
        Assert.Equal(path.Split('/')[^2], name);
        Assert.Matches("^conjecture(-[a-z0-9]+)+$", name);
        Assert.InRange(name.Length, 1, 64);
        Assert.InRange(Regex.Replace(header.Groups["description"].Value, @"\s+", " ").Trim().Length, 1, 1024);
    }

    [GeneratedRegex(@"\A---\r?\nname: (?<name>\S+)\r?\ndescription: >\r?\n(?<description>(  .+\r?\n)+)---\r?\n")]
    private static partial Regex Header();
}