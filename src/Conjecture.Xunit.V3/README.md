# Conjecture.Xunit.V3

Property-based testing with [Conjecture](https://github.com/kommundsen/Conjecture) for xUnit v3. Write `[PropertyTest]` instead of `[Fact]`, and the parameters get random values.

## Install

```
dotnet add package Conjecture.Xunit.V3
```

Needs version 4.x of `xunit.v3`. With 3.x, use `Conjecture.Xunit.V3` 0.32.0. With xUnit v2, [add a project for xUnit v3](https://ommundsen.dev/Conjecture/articles/how-to/add-to-existing-solution.html).

## Usage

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

Run it with `dotnet test`. Conjecture tries 100 random lists. When one fails, it shows the smallest failing list it can find, and a seed to repeat it.

The [quick start](https://ommundsen.dev/Conjecture/articles/quick-start.html) goes on from here.

## Links

- [GitHub](https://github.com/kommundsen/Conjecture)
- [Documentation](https://ommundsen.dev/Conjecture/)
- [License](https://github.com/kommundsen/Conjecture/blob/main/LICENSE-MIT.txt)
