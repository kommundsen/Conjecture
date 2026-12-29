# Conjecture.NUnit

Property-based testing with [Conjecture](https://github.com/kommundsen/Conjecture) for NUnit. Write `[PropertyTest]` instead of `[Test]`, and the parameters get random values.

## Install

```
dotnet add package Conjecture.NUnit
```

## Usage

```csharp
using Conjecture;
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

Run it with `dotnet test`. Conjecture tries 100 random lists. When one fails, it shows the smallest failing list it can find, and a seed to repeat it.

The [quick start](https://ommundsen.dev/Conjecture/articles/quick-start.html) goes on from here.

## Links

- [GitHub](https://github.com/kommundsen/Conjecture)
- [Documentation](https://ommundsen.dev/Conjecture/)
- [License](https://github.com/kommundsen/Conjecture/blob/main/LICENSE-MIT.txt)
