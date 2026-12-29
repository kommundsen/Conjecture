# Conjecture.MSTest

Property-based testing with [Conjecture](https://github.com/kommundsen/Conjecture) for MSTest. Write `[PropertyTest]` instead of `[TestMethod]`, and the parameters get random values.

## Install

```
dotnet add package Conjecture.MSTest
```

## Usage

```csharp
using Conjecture;
using Microsoft.VisualStudio.TestTools.UnitTesting;

[TestClass]
public class SortTests
{
    [PropertyTest]
    public void Sorting_is_idempotent(List<int> items)
    {
        List<int> sorted = items.OrderBy(x => x).ToList();
        List<int> sortedTwice = sorted.OrderBy(x => x).ToList();
        CollectionAssert.AreEqual(sorted, sortedTwice);
    }
}
```

Run it with `dotnet test`. Conjecture tries 100 random lists. When one fails, it shows the smallest failing list it can find, and a seed to repeat it.

The [quick start](https://ommundsen.dev/Conjecture/articles/quick-start.html) goes on from here.

## Links

- [GitHub](https://github.com/kommundsen/Conjecture)
- [Documentation](https://ommundsen.dev/Conjecture/)
- [License](https://github.com/kommundsen/Conjecture/blob/main/LICENSE-MIT.txt)
