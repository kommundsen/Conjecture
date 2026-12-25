- Be extremely concise in your responses. Sacrifice grammer for concision
- Never auto-commit code. Commits are only to be done if explicitly prompted for.
- Follow .editorconfig rules when writing code.
- Use workspace-relative paths in all tool calls (not absolute paths)

## Context and glossary

When discussing terms naming new concepts and types etc referer `./CONTEXT.md` for glossary and rules.

## Build & Test

`dotnet format` runs automatically via hook after every .cs file edit — no need to run manually.

```bash
dotnet build src/                                                     # check for warnings
dotnet test src/ --filter "FullyQualifiedName~Target" --no-build      # safe after build
dotnet test src/                                                      # full suite (review only)
```

A filtered run skips `Conjecture.SelfTests` and `Conjecture.FSharp.Expecto.Tests`. Run them with `dotnet test src/<project>`.

## Code Style

`.editorconfig` holds the style rules, and the build enforces most of them as errors. Read it before writing code. The build doesn't catch these two:

- Use `var`. Older code still has explicit types until #722 converts it: leave those alone in unrelated changes.
- Use expression bodies for properties that only return a value.

## Project Structure

Solution file: `src/Conjecture.slnx`

### Projects and their tests

The tests of `src/Conjecture.X/` are in `src/Conjecture.X.Tests/`. The exceptions:

- `src/Conjecture.Analyzers.CodeFixes/`: tested in `src/Conjecture.Analyzers.Tests/`
- `src/Conjecture.SelfTests/`: tests Conjecture with Conjecture, and has no production project of its own

New test files go in the paired test project, mirroring the production file's relative path.

### Other locations

- Architecture decisions (ADRs): `docs/decisions/`
- Documentation site: `docs/site`
- Public API surface: each non-test project has `PublicAPI.Unshipped.txt` — new public symbols must be declared here (enforced by RS0016 at build time; the compiler error includes the exact signature to copy in)
- GitHub repo: `kommundsen/Conjecture`
