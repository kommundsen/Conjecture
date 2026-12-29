---
name: diataxis
description: >
  Write or change pages in `docs/site`, following Diataxis (https://diataxis.fr/). Use for tutorials, how-to guides,
  reference and explanation pages, and when a new feature needs docs.
---

# Write docs

## Choose the kind of page

| The reader wants to | Kind | Folder in `docs/site/articles/` |
|---|---|---|
| Learn by following along | Tutorial | `tutorials/`, numbered |
| Solve one problem | How-to | `how-to/`, named `verb-the-noun.md` |
| Look up a fact | Reference | `reference/` |
| Understand why it works this way | Explanation | `explanation/` |

Keep a page to one kind, and link to the others. First look for an existing page to extend. Most features need a how-to guide and a few lines in a reference page.

- **Tutorial:** working code first, then what it did. One new idea at a time, no lists of options.
- **How-to:** say in a sentence or two when you need it, then show the solution. Leave out theory.
- **Reference:** complete and exact. Types, defaults and limits, mostly in tables.
- **Explanation:** start from the reader's question. Be honest about limits and costs.

## Style

- Short, plain, ordinary sentences. No slogans, no padding, no summary at the end.
- No jargon about how Conjecture works inside.
- No em dashes in the text, and no bold words at the start of list items.
- Use the terms in `CONTEXT.md`.
- The README in the root doesn't repeat the docs. It only has a short description, how to contribute, and links.

## Rules

- Read the public API (`PublicAPI.*.txt`) and the code before you describe a feature.
- Add new pages to the `toc.yml` of the folder.
- Don't rename pages or headings that the changelog or the code links to.
- Each setting is described in `reference/settings.md` only. Link to it.
- When the code differs between test frameworks, show all three in tabs:

  ````markdown
  # [xUnit v3](#tab/xunit-v3)

  ```csharp
  ```

  # [NUnit](#tab/nunit)

  ```csharp
  ```

  # [MSTest](#tab/mstest)

  ```csharp
  ```

  ***
  ````

## Check

- `dotnet test src/Conjecture.DocsTests` compiles every C# sample. Its README says how to write samples and how to skip one.
- `docfx docs/site/docfx.json` reports broken links to pages, but not wrong anchors. Check those yourself.
