---
_layout: landing
---

# Conjecture

Property-based testing for .NET, based on Python's [Hypothesis](https://hypothesis.readthedocs.io/).

You write a rule that your code should follow. Conjecture tries to break it with generated input, and shrinks a failing input to a small example.

```csharp
using Conjecture;

public class SortTests
{
    [PropertyTest]
    public bool Sorting_twice_changes_nothing(List<int> items)
    {
        var sorted = items.OrderBy(x => x).ToList();
        var sortedTwice = sorted.OrderBy(x => x).ToList();
        return sorted.SequenceEqual(sortedTwice);
    }
}
```

`dotnet test` runs this with 100 different lists.

## Get started

- [Playground](playground/index.html): try it in your browser
- [Quick Start](articles/quick-start.md): write your first property test
- [Tutorials](articles/tutorials/01-your-first-property-test.md): learn it step by step
- [Porting Guide](articles/porting-guide.md): if you know Hypothesis

## Install

Pick the package for your test framework:

```bash
# Pick the adapter for your test framework:
dotnet add package Conjecture.Xunit.V3   # xUnit v3
dotnet add package Conjecture.NUnit      # NUnit
dotnet add package Conjecture.MSTest     # MSTest
```

See [Install](articles/how-to/install.md) for the versions you need.

## What it can do

- Generate [your own types](articles/how-to/use-source-generators.md), without attributes in production code
- Shrink any value, and say [which other values fail](articles/explanation/shrinking.md#which-other-values-fail)
- Report [several bugs](articles/how-to/find-several-bugs.md) from one run
- Show [what a passing test tested](articles/how-to/see-what-was-tested.md)
- Test [stateful systems](articles/how-to/test-stateful-systems.md) and [chains of calls](articles/how-to/test-chains-of-calls.md)
- Find [race conditions](articles/how-to/find-race-conditions.md), [slow code](articles/how-to/test-for-slowness.md) and [missing clean-up](articles/how-to/test-clean-up-after-failures.md)
- [Compare old and new code](articles/how-to/compare-old-and-new-code.md)
- Check [Equals, CompareTo and Parse](articles/how-to/check-interface-rules.md)
