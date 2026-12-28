# How to install Conjecture

Conjecture requires **.NET 10** or later. [Versions and compatibility](../reference/versions.md) says what an update can change.

## Install the adapter package

Install the package for your test framework. Each adapter transitively references `Conjecture.Core` — you only need one package.

| Test framework | Package |
|---|---|
| xUnit v3, version 4.x of `xunit.v3` | `Conjecture.Xunit.V3` |
| NUnit, version 4.5.1 or later | `Conjecture.NUnit` |
| MSTest, version 4.5.3 or later | `Conjecture.MSTest` |

# [xUnit v3](#tab/xunit-v3)

```bash
dotnet add package Conjecture.Xunit.V3
```

With `xunit.v3` 3.x, use `Conjecture.Xunit.V3` 0.32.0. With xUnit v2, [add a project for xUnit v3](add-to-existing-solution.md#your-solution-uses-xunit-v2).

# [NUnit](#tab/nunit)

```bash
dotnet add package Conjecture.NUnit
```

# [MSTest](#tab/mstest)

```bash
dotnet add package Conjecture.MSTest
```

***

## Add the using directive

Everything is in one namespace, whichever packages you installed:

```csharp
using Conjecture;   // [PropertyTest], Strategy, Property, ConjectureSettings, ...
```

## Analyzers and source generator

Roslyn analyzers and the source generator for your own types are bundled into `Conjecture.Core` and activate automatically — no additional packages needed.

## Next

- [Quick Start](../quick-start.md) — write and run your first property test in 5 minutes
- [How to add Conjecture to an existing solution](add-to-existing-solution.md) — also next to xUnit v2
