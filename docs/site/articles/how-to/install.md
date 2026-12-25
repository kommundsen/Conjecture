# How to install Conjecture

Conjecture requires **.NET 10** or later.

## Install the adapter package

Install the package for your test framework. Each adapter transitively references `Conjecture.Core` — you only need one package.

| Test framework | Package |
|---|---|
| xUnit v3 | `Conjecture.Xunit.V3` |
| NUnit 4 | `Conjecture.NUnit` |
| MSTest | `Conjecture.MSTest` |

# [xUnit v3](#tab/xunit-v3)

```bash
dotnet add package Conjecture.Xunit.V3
```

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
using Conjecture;   // [Property], Strategy, Property, Assume, ConjectureSettings, ...
```

NUnit has its own `[Property]` and `Assume`, so say which ones you mean:

```csharp
using NUnit.Framework;
using Assume = Conjecture.Assume;
using PropertyAttribute = Conjecture.PropertyAttribute;
```

## Analyzers and source generator

Roslyn analyzers and the `[Arbitrary]` source generator are bundled into `Conjecture.Core` and activate automatically — no additional packages needed.

## Next

[Quick Start](../quick-start.md) — write and run your first property test in 5 minutes.
