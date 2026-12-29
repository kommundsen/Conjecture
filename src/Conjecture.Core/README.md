# Conjecture.Core

Property-based testing for .NET, based on [Hypothesis](https://github.com/HypothesisWorks/hypothesis). You write a rule that your code should follow, and Conjecture tries to break it with random input. When it finds a failure, it shrinks the input to a small example.

## Install

```
dotnet add package Conjecture.Core
```

You also need the package for your test framework: [`Conjecture.Xunit.V3`](https://www.nuget.org/packages/Conjecture.Xunit.V3), [`Conjecture.NUnit`](https://www.nuget.org/packages/Conjecture.NUnit), or [`Conjecture.MSTest`](https://www.nuget.org/packages/Conjecture.MSTest).

## Usage

```csharp
using Conjecture;

public class ListTests
{
    [PropertyTest]
    public bool ReversingTwiceIsIdentity(List<int> xs)
    {
        IEnumerable<int> reversed = xs.AsEnumerable().Reverse().Reverse();
        return xs.SequenceEqual(reversed);
    }
}
```

To choose the values of a parameter yourself, write an `IStrategyProvider`:

```csharp
using Conjecture;

public sealed class SmallPositiveInt : IStrategyProvider<int>
{
    public Strategy<int> Create() => Strategy.Integers<int>(1, 100);
}

public class MathTests
{
    [PropertyTest]
    public bool AdditionIsCommutative([From<SmallPositiveInt>] int a, [From<SmallPositiveInt>] int b)
    {
        return a + b == b + a;
    }
}
```

## Links

- [GitHub](https://github.com/kommundsen/Conjecture)
- [Documentation](https://ommundsen.dev/Conjecture/)
- [License](https://github.com/kommundsen/Conjecture/blob/main/LICENSE-MIT.txt)