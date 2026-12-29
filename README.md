![Conjecture Banner](assets/conjecture-banner.png)

[![CI](https://github.com/kommundsen/Conjecture/actions/workflows/ci.yml/badge.svg)](https://github.com/kommundsen/Conjecture/actions/workflows/ci.yml)
[![Docs](https://github.com/kommundsen/Conjecture/actions/workflows/docs.yml/badge.svg)](https://github.com/kommundsen/Conjecture/actions/workflows/docs.yml)
[![Release](https://github.com/kommundsen/Conjecture/actions/workflows/release.yml/badge.svg)](https://github.com/kommundsen/Conjecture/actions/workflows/release.yml)
[![Docs](https://img.shields.io/badge/docs-ommundsen.dev-blue)](https://ommundsen.dev/Conjecture/)

[![Conjecture.Core](https://img.shields.io/nuget/v/Conjecture.Core?label=Conjecture.Core)](https://www.nuget.org/packages/Conjecture.Core)
[![Conjecture.Xunit.V3](https://img.shields.io/nuget/v/Conjecture.Xunit.V3?label=Xunit.V3)](https://www.nuget.org/packages/Conjecture.Xunit.V3)
[![Conjecture.NUnit](https://img.shields.io/nuget/v/Conjecture.NUnit?label=NUnit)](https://www.nuget.org/packages/Conjecture.NUnit)
[![Conjecture.MSTest](https://img.shields.io/nuget/v/Conjecture.MSTest?label=MSTest)](https://www.nuget.org/packages/Conjecture.MSTest)

## What is it?

[Hypothesis](https://github.com/HypothesisWorks/hypothesis)'s engine, reimagined for idiomatic C#. Write tests that describe *what* your code should do, and let Conjecture generate hundreds of random inputs to find the edge cases you'd never think of. When it finds a failure, it automatically **shrinks** the input to the smallest possible counterexample — no hand-written cases required.

## Install

Pick the adapter for your test framework:

```bash
dotnet add package Conjecture.Xunit.V3   # xUnit v3
dotnet add package Conjecture.NUnit      # NUnit
dotnet add package Conjecture.MSTest     # MSTest
```

## Quick Example

```csharp
using Conjecture;

public class SortTests
{
    [PropertyTest]
    public bool Sorting_is_idempotent(List<int> items)
    {
        List<int> sorted = items.OrderBy(x => x).ToList();
        List<int> sortedTwice = sorted.OrderBy(x => x).ToList();
        return sorted.SequenceEqual(sortedTwice);
    }
}
```

Run with `dotnet test`. Conjecture generates random lists, runs the property 100 times, and if it fails, shrinks the input to the minimal failing case.

## Features

- **Automatic test generation** — generates random inputs from type-aware strategies
- **Intelligent shrinking** — finds the smallest input that fails, for every type, without any code from you
- **Explained failures** — says which other values fail, such as `count = 1001  // fails from 1001 up`
- **Constants from your code** — tries the numbers, texts and dates that the code under test compares with, such as `4096` for `if (size == 4096)`
- **Finds several bugs in one run** — a failing test shows each different failure, and `Property.KnownBug` skips the ones you can't fix yet
- **Checks `Equals`, `CompareTo` and `Parse`** — `Property.ForAllInterfaceRules` finds mistakes in the interfaces that a type implements, such as equal values with different hash codes
- **Shows what was tested** — a passing test says what kinds of values it got, and `Property.Label` can require a share of them
- **LINQ composition** — build complex strategies with `Select`, `Where`, `SelectMany`
- **Test frameworks** — xUnit v3, NUnit and MSTest
- **Source generators** — make values of your own types, without attributes in production code
- **Roslyn analyzers** — catch common mistakes at compile time
- **Stateful testing** — model systems as state machines, sync or async, and explore command sequences
- **Chains of calls** — generate LINQ queries and the calls of fluent APIs, and compare two implementations with `Strategy.CallChains`
- **Race conditions** — run commands on two threads, and check that some order of them explains the answers
- **Targeted testing** — steer generation toward extremes with `Property.Maximize` / `Property.Minimize`
- **Linked data** — generate orders that belong to a customer, or employees with a manager, with links that stay right while an example shrinks
- **Recursive strategies** — generate bounded-depth trees and self-referential types
- **Example database** — persist failing inputs for automatic regression prevention
- **Reproduction export** — write a runnable `.cs` repro of any failing input via `ExportReproduction`
- **Structured logging** — structured events for generation, shrinking, and targeting phases

## Packages

| Package | Purpose |
|---|---|
| [`Conjecture.Core`](https://www.nuget.org/packages/Conjecture.Core) | Engine, strategies (regex and time included), analyzers and source generator. Every adapter brings it along. |
| [`Conjecture.Xunit.V3`](https://www.nuget.org/packages/Conjecture.Xunit.V3) | `[PropertyTest]` for xUnit v3. |
| [`Conjecture.NUnit`](https://www.nuget.org/packages/Conjecture.NUnit) | `[PropertyTest]` for NUnit. |
| [`Conjecture.MSTest`](https://www.nuget.org/packages/Conjecture.MSTest) | `[PropertyTest]` for MSTest. |

## Retired packages

Version 0.31.0 cut Conjecture down to the packages above. Published versions of the others keep working, and their code is at tag [`v0.30.0`](https://github.com/kommundsen/Conjecture/tree/v0.30.0). [Decision 0067](https://github.com/kommundsen/Conjecture/blob/main/docs/decisions/0067-focus-on-four-packages.md) says which ones and why.

## Documentation

Full documentation is at **[ommundsen.dev/Conjecture](https://ommundsen.dev/Conjecture/)**:

- [Quick Start](https://ommundsen.dev/Conjecture/articles/quick-start.html) — write your first property test in 5 minutes
- [Tutorials](https://ommundsen.dev/Conjecture/articles/tutorials/01-your-first-property-test.html) — learn property-based testing step by step
- [API Reference](https://ommundsen.dev/Conjecture/api/) — auto-generated from source
- [Porting Guide](https://ommundsen.dev/Conjecture/articles/porting-guide.html) — coming from Python Hypothesis?
- [Versions and compatibility](https://ommundsen.dev/Conjecture/articles/reference/versions.html) — what an update can change, and how long a seed works
- [Changelog](CHANGELOG.md)

## Credit

Conjecture is a .NET implementation of [Hypothesis]'s property-based testing engine. The shrinking algorithm, choice-sequence IR, targeting, and example database all derive from the work of [David R. MacIver](https://www.drmaciver.com/), [Zac Hatfield-Dodds](https://zhd.dev/), and the broader Hypothesis [contributors](https://github.com/HypothesisWorks/hypothesis/blob/master/AUTHORS.rst). The C# API surface, source generators, and analyzer integrations are original to this project.

## License

Source code: [MPL-2.0](LICENSE.txt) | NuGet packages: [MIT](LICENSE-MIT.txt)

[Hypothesis]: https://github.com/HypothesisWorks/hypothesis
