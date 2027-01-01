- Be extremely concise in your responses. Sacrifice grammer for concision
- Never auto-commit code. Commits are only to be done if explicitly prompted for.
- Follow .editorconfig rules when writing code.
- Use workspace-relative paths in all tool calls (not absolute paths)

## Context and glossary

When discussing terms naming new concepts and types etc referer `./CONTEXT.md` for glossary and rules.

## Build & Test

A hook fixes the whitespace of every .cs file you edit. Fix the other style errors once, when you're done, and read the diff:

```bash
dotnet format src/ --include <changed files> --exclude-diagnostics IDE0130
```

```bash
dotnet build src/                                                     # check for warnings
dotnet test src/ --filter "FullyQualifiedName~Target" --no-build      # safe after build
dotnet test src/                                                      # full suite (review only)
```

## Code Style

`.editorconfig` holds the style rules. Read it before writing code. The build reports most of them as errors, unused usings too. It misses this one:

- Use expression bodies for properties that only return a value.

## Workflow

- Write a failing test before the code that makes it pass.
- Commit subject: imperative, under 72 characters, says what changes for users, such as `Shrink long strings in fewer runs`. Add a body when the reason isn't obvious.
- Record larger design choices with the `decision` skill.

## Project Structure

Solution file: `src/Conjecture.slnx`

### Projects and their tests

The tests of `src/Conjecture.X/` are in `src/Conjecture.X.Tests/`. The exceptions:

- `src/Conjecture.Analyzers.CodeFixes/`: tested in `src/Conjecture.Analyzers.Tests/`
- `src/Conjecture.DocsTests/`: compiles the C# samples in `docs/site` and the READMEs, see its README

New test files go in the paired test project, mirroring the production file's relative path.

### Other locations

- `src/Shared/`: the settings of `[PropertyTest]`, compiled into all three packages for test frameworks
- `src/Shared/skills/`: skills for the coding agents of our users, packed into the same three packages. Change them together with the API
- Architecture decisions (ADRs): `docs/decisions/`
- Documentation site: `docs/site`
- Public API surface: each non-test project has `PublicAPI.Unshipped.txt` — new public symbols must be declared here (enforced by RS0016 at build time; the compiler error includes the exact signature to copy in)
- GitHub repo: `kommundsen/Conjecture`
