# 0090. Ship skills in the packages

**Date:** 2027-01-01
**Status:** Accepted

## Context

Coding agents write many property tests, and two things need judgment that a library can't have: which rules are worth testing, and whether the tests would notice a mistake. A theorem prover showed the second one: all tests of its kernel passed, and they still missed 8 of 28 planted mistakes, of which 4 seem harmless.

Microsoft [described in November 2026](https://devblogs.microsoft.com/dotnet/delivering-skills-in-nuget-packages) how a NuGet package can contain skills, in `skills/<name>/SKILL.md`. Its tool `dotnet-package-skills` copies them to the repository of the user.

## Decision

`Conjecture.Xunit.V3`, `Conjecture.NUnit` and `Conjecture.MSTest` contain the skills `conjecture-write-properties` and `conjecture-plant-mistakes`. Their source is in `src/Shared/skills/`.

- **In the packages for test frameworks, not in `Conjecture.Core`.** The tool only looks in packages that a project references directly. Most test projects only reference the package for their test framework.
- **The same names in all three.** The tool refuses two skills with the same name, so a solution with two test frameworks must choose one with `--source`. Names with the package in them would avoid that, but every other user would get a longer name, and such a solution would get each skill twice.
- **The names start with `conjecture-`** and have no dots. The tool suggests the package name as the start, but the format of [agentskills.io](https://agentskills.io) only allows letters, digits and hyphens.
- **Conjecture.DocsTests checks them.** It compiles their samples and checks their headers, because an agent silently ignores a skill with a wrong header.

## Consequences

- A skill goes out of date like the docs, so a change of the API must also look there.
- After an update of the package, users must run the tool again.
- By default, the tool copies to `.agents/skills`, which Claude Code 2.1.358 doesn't read. The docs tell its users to choose `.claude/skills`. Conjecture can't change this from inside the package.
- The tool is a preview. The folder in the package could still change.

## Alternatives Considered

- **An MCP server.** It is one more thing to install and run, and the skills are only text.
- **A feature that plants mistakes.** Choosing mistakes that matter means understanding the code. Tools such as Stryker.NET already make the mechanical ones.
- **A plugin in this repository.** It would not follow the version of the package that a project uses. It can come later, from the same files.
