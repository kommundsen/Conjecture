# How to install Conjecture

You need .NET 10 or later, and one package for your test framework:

| Test framework | Package |
|---|---|
| xUnit v3, version 4.x of `xunit.v3` | `Conjecture.Xunit.V3` |
| NUnit 4, version 4.5.1 or later, or NUnit 5 | `Conjecture.NUnit` |
| MSTest 4, version 4.5.3 or later | `Conjecture.MSTest` |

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

Everything is in one namespace:

```csharp
using Conjecture;   // [PropertyTest], Strategy, Property, ConjectureSettings, ...
```

The package also brings [analyzers](../reference/analyzers.md) and a source generator for [your own types](use-source-generators.md).

## Next

- [Quick Start](../quick-start.md)
- [How to add Conjecture to an existing solution](add-to-existing-solution.md)
- [Versions and compatibility](../reference/versions.md)
