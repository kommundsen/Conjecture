---
_layout: landing
---

# Conjecture

**Property-based testing for .NET** — a ground-up port of Python's [Hypothesis](https://hypothesis.readthedocs.io/) to C#.

Write tests that describe *what* your code should do, and let Conjecture generate hundreds of random inputs to find the edge cases you'd never think of. When it finds a failure, it automatically **shrinks** the input to the smallest possible counterexample.

## Quick Example

```csharp
using Conjecture;

public class SortTests
{
    [PropertyTest]
    public bool Sorting_is_idempotent(List<int> items)
    {
        var sorted = items.OrderBy(x => x).ToList();
        var sortedTwice = sorted.OrderBy(x => x).ToList();
        return sorted.SequenceEqual(sortedTwice);
    }
}
```

No hand-written test cases. Conjecture generates random lists, runs the property 100 times, and if it fails, shrinks the input to the minimal failing case.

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
- **Recursive strategies** — generate bounded-depth trees and self-referential types
- **Example database** — persist failing inputs for automatic regression prevention
- **Reproduction export** — write a runnable `.cs` repro of any failing input via `ExportReproduction`
- **Structured logging** — structured events for generation, shrinking, and targeting phases

## Install

```bash
# Pick the adapter for your test framework:
dotnet add package Conjecture.Xunit.V3   # xUnit v3
dotnet add package Conjecture.NUnit      # NUnit
dotnet add package Conjecture.MSTest     # MSTest
```

## Retired packages

Version 0.31.0 cut Conjecture down to 4 packages: Core, Xunit.V3, NUnit and MSTest. Published versions of the others keep working, and their code is at tag [`v0.30.0`](https://github.com/kommundsen/Conjecture/tree/v0.30.0). [Decision 0067](https://github.com/kommundsen/Conjecture/blob/main/docs/decisions/0067-focus-on-four-packages.md) says which ones and why.

## Get Started

- [Playground](playground/index.html) — edit and run properties in your browser, without installing anything
- [Install](articles/how-to/install.md) — package names and requirements
- [Quick Start](articles/quick-start.md) — write your first property test in 5 minutes
- [Tutorials](articles/tutorials/01-your-first-property-test.md) — learn property-based testing step by step
- <xref:Conjecture?text=API+Reference> — auto-generated from source
- [Porting Guide](articles/porting-guide.md) — coming from Python Hypothesis?
- [Versions and compatibility](articles/reference/versions.md) — what an update can change, and how long a seed works
