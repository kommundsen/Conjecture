# Tests of the docs

Compiles the C# samples in `docs/site`, in the READMEs and in the skills in `src/Shared/skills`, with the analyzers and source generators of Conjecture. A sample that doesn't compile fails `dotnet test`, with the line in the page. The samples aren't run, because many of them show a test that fails.

- **A sample can be a part of a file:** types, methods, statements, or a mix. End statements with `;`.
- **It can use what comes before it.** Other names, such as a type that only the text mentions, or a `using`, go in `Context`, in a file with the path of the page.
- **`...` stands for code**, as in `=> ...;` and `{ ... }`.
- **Two versions of the same code** can be in one block. The second one starts with `// Fix` or `// Better`, or declares the same name again.
- **Warnings from Conjecture** must match the comments. If a comment behind the code mentions `CON101`, that line must give CON101, and other lines must not give a warning without a comment.
- **Signatures** such as `Strategy<bool> Strategy.Booleans()` are compared with the public API.
- **The test framework** is xUnit, unless the sample is in another tab or has another `using`. `<!-- sample: MSTest -->` above it chooses MSTest.
- **To skip a sample**, write the reason above it: `<!-- sample: not compiled, unions need .NET 11 -->`
