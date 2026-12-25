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

## Add using directives

All core types live in `Conjecture.Core`. The `[Property]` attribute and parameter resolution attributes come from the adapter namespace:

# [xUnit v3](#tab/xunit-v3)

```csharp
using Conjecture.Core;       // Strategy, Property, Assume, ConjectureSettings, ...
using Conjecture.Xunit.V3;  // [Property], [Sample], [From<T>], [FromMethod], ...
```

# [NUnit](#tab/nunit)

```csharp
using Conjecture.Core;   // Strategy, Property, Assume, ConjectureSettings, ...
using NUnit.Framework;
using PropertyAttribute = Conjecture.NUnit.PropertyAttribute;
```

# [MSTest](#tab/mstest)

```csharp
using Conjecture.Core;    // Strategy, Property, Assume, ConjectureSettings, ...
using Conjecture.MSTest;  // [Property], [Sample], [From<T>], [FromMethod], ...
```

***

## Analyzers and source generator

Roslyn analyzers and the `[Arbitrary]` source generator are bundled into `Conjecture.Core` and activate automatically — no additional packages needed.

## Next

[Quick Start](../quick-start.md) — write and run your first property test in 5 minutes.
