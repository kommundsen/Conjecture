# Conjecture.NUnit

NUnit adapter for [Conjecture](https://github.com/kommundsen/Conjecture) property-based testing. Use `[PropertyTest]` in place of `[Test]` to drive an NUnit method with random inputs and automatic shrinking on failure.

## Install

```
dotnet add package Conjecture.Core
dotnet add package Conjecture.NUnit
```

## Usage

```csharp
using NUnit.Framework;

[TestFixture]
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

NUnit has its own `[PropertyTest]` attribute, so the `using` alias picks the one from Conjecture.

Run with `dotnet test`. Conjecture executes the property 100 times against random `List<int>` inputs; on failure, it shrinks to the minimal failing list and reports a reproducible seed.

Set `[PropertyTest(ExportReproduction = true)]` to write a runnable `.cs` repro alongside the failure. See [Export reproductions](https://ommundsen.dev/Conjecture/articles/how-to/export-repros.html).


## Links

- [GitHub](https://github.com/kommundsen/Conjecture)
- [Documentation](https://ommundsen.dev/Conjecture/)
- [License](https://github.com/kommundsen/Conjecture/blob/main/LICENSE-MIT.txt)
