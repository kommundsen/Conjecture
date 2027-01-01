# How to use Conjecture with a coding agent

The packages for test frameworks contain two skills for coding agents, such as Claude Code, GitHub Copilot and Codex. A skill is a text with instructions that the agent reads when it fits the task.

| Skill | What the agent does |
|---|---|
| `conjecture-write-properties` | Finds what is worth testing in your code, writes the properties, and checks that they test something |
| `conjecture-plant-mistakes` | Puts realistic mistakes in a copy of your code, counts which ones your tests find, and improves the tests for the others |

The skills are in `Conjecture.Xunit.V3`, `Conjecture.NUnit` and `Conjecture.MSTest`, from version 1.1. They always fit the version that you use.

## Add the skills to your repository

Agents don't look for skills in NuGet packages. Microsoft's tool [dotnet-package-skills](https://www.nuget.org/packages/dotnet-package-skills) copies them to your repository. It is still a preview. In the folder of your solution:

```bash
dotnet tool install --global dotnet-package-skills --prerelease
dotnet restore
dotnet-package-skills install
```

This copies the skills of all packages that your projects reference to `.agents/skills`. For Claude Code, choose its own folder:

```bash
dotnet-package-skills install --destination .claude/skills
```

Your agent follows these texts, so read them first, as you would with a script.

Run the last command again after each update of the package.

## Use them

Ask for what you want, and name the code:

```text
Write property tests for the discount rules in Pricing.cs.
```

```text
Are the tests of Pricing.cs good enough? Plant mistakes and see what they miss.
```

The second one builds once and then runs the tests for each mistake. With slow tests, name the test class too. Your own files only get better tests, because the mistakes go in a copy.

## When two projects use different test frameworks

If one project uses `Conjecture.Xunit.V3` and another one `Conjecture.NUnit`, the tool says `multiple package skills target the same destination` and copies neither. The skills are the same in all three packages, so take them from one:

```bash
dotnet-package-skills install --source tests/MyProject.Tests
```

## See also

- [How to see what a property tested](see-what-was-tested.md)
- [How to test a checker with almost valid values](test-with-almost-valid-values.md)
- [Delivering skills in NuGet packages](https://devblogs.microsoft.com/dotnet/delivering-skills-in-nuget-packages), on the .NET blog
