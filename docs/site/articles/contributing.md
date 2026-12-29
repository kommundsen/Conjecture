# Contributing

Contributions are welcome. You need the .NET 10 SDK.

```bash
git clone https://github.com/kommundsen/Conjecture.git
cd Conjecture
dotnet build src/
dotnet test src/
```

To run some of the tests, or the benchmarks:

```bash
dotnet test src/ --filter "FullyQualifiedName~SomeTestName"
dotnet run --project src/Conjecture.Benchmarks -c Release
```

## Projects

| Project | What it has |
|---|---|
| `Conjecture.Core` | Strategies, generation, shrinking and settings |
| `Conjecture.Xunit.V3`, `Conjecture.NUnit`, `Conjecture.MSTest` | `[PropertyTest]` for each test framework |
| `Conjecture.Generators` | The source generator for your own types. Part of the Core package |
| `Conjecture.Analyzers`, `Conjecture.Analyzers.CodeFixes` | The rules CON101 to CON120, and their fixes. Part of the Core package |
| `Conjecture.SelfTests` | Tests Conjecture with Conjecture |
| `Conjecture.DocsTests` | Compiles the samples in these docs |
| `Conjecture.Benchmarks` | Performance tests |

The tests of a project are in the project with the same name and `.Tests`.

## Code

- Follow `.editorconfig`. The build checks it, and warnings are errors.
- Write XML comments on public and protected members.
- Don't use `.Result` or `.GetAwaiter().GetResult()`. Make the caller `async`.

## Pull requests

- All tests pass, and the build has no warnings.
- A larger design choice has a decision record in [`docs/decisions/`](https://github.com/kommundsen/Conjecture/tree/main/docs/decisions). Read the existing ones before you change how something works.

The source code is under [MPL-2.0](https://mozilla.org/MPL/2.0/), and the NuGet packages under [MIT](https://opensource.org/licenses/MIT).
