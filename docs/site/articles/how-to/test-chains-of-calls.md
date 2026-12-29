# How to test chains of calls

Fluent APIs, LINQ queries and builders have methods that you can call in any order. Each one is easy to test alone, and the bugs are in the combinations: `Take` works, but not after `Skip`. `Strategy.CallChains` generates such combinations.

## Compare two implementations

Say that a new class should do the same as a simple one, but without copying the numbers:

```csharp
public interface INumbers
{
    INumbers Skip(int count);
    INumbers Take(int count);
    int[] ToArray();
}

public sealed class SimpleNumbers(int[] items) : INumbers
{
    public INumbers Skip(int count) => new SimpleNumbers([.. items.Skip(count)]);
    public INumbers Take(int count) => new SimpleNumbers([.. items.Take(count)]);
    public int[] ToArray() => items;
}

public sealed class FastNumbers(int[] items, int start, int end) : INumbers
{
    public INumbers Skip(int count) => new FastNumbers(items, Math.Min(start + count, end), end);
    public INumbers Take(int count) => new FastNumbers(items, start, Math.Min(count, end));
    public int[] ToArray() => items[start..Math.Max(start, end)];
}
```

Add the calls that a chain can have, and run each chain on both classes with [`Property.ForAllEqual`](compare-old-and-new-code.md):

```csharp
public class FastNumbersTests
{
    private static readonly int[] Numbers = [1, 2, 3, 4, 5];

    private static readonly Strategy<CallChain<INumbers, int[]>> Chains =
        Strategy.CallChains<INumbers, int[]>(calls => calls
            .Add((INumbers n, int count) => n.Skip(count), Strategy.Integers(0, 6))
            .Add((INumbers n, int count) => n.Take(count), Strategy.Integers(0, 6))
            .Add((INumbers n) => n.ToArray()));

    [Fact]
    public async Task FastNumbers_WorksLikeSimpleNumbers()
    {
        await Property.ForAllEqual(
            Chains,
            chain => chain.Run(new SimpleNumbers(Numbers)),
            chain => chain.Run(new FastNumbers(Numbers, 0, Numbers.Length)));
    }
}
```

- **`CallChains<TStart, TResult>`** says what a chain starts with and what its last call returns.
- **`Add`** takes a lambda that makes the call, and a strategy for each generated argument. Write the types of the lambda's parameters. For more than two arguments, use a strategy that makes a tuple.
- **`Run`** makes the calls. Until then, nothing is called.

The failure shows the shortest chain that fails, as C#:

```text
Falsifying example found after 59 examples (shrunk 4 times)
value = start.Skip(1).Take(1).ToArray()
Reproduce with: new ConjectureSettings { Seed = 0x40FD64DCCBB3359E }
The implementations give different answers:
  expected  [2]
  actual    []
```

`Take` forgets to add `start`.

## Let the types decide what comes next

A call can follow every call that returns its first parameter's type, or a type that derives from it. So `ThenBy` only comes after `OrderBy`, and `Count` ends the chain unless there is a call on an `int`. Here, chains of LINQ calls run on a database and on a list:

```csharp
public record Item(int Id, int Price, string Name);

public static Strategy<CallChain<IQueryable<Item>, object?>> Queries() =>
    Strategy.CallChains<IQueryable<Item>, object?>(calls =>
    {
        calls.Add((IQueryable<Item> q, int price) => q.Where(x => x.Price > price), Strategy.Integers(0, 10));
        calls.Add((IQueryable<Item> q) => q.OrderBy(x => x.Price));
        calls.Add((IOrderedQueryable<Item> q) => q.ThenBy(x => x.Id));
        calls.Add((IQueryable<Item> q) => q.Select(x => x.Price));
        calls.Add((IQueryable<Item> q) => q.Select(x => x.Name));
        AddForAnyType<Item>(calls);
        AddForAnyType<int>(calls);
        AddForAnyType<string>(calls);
    });

private static void AddForAnyType<T>(CallChainConfiguration calls)
{
    calls.Add((IQueryable<T> q) => q.Distinct());
    calls.Add((IQueryable<T> q) => q.Count());
}
```

- **With `object?` as the result,** a chain can end with any call.
- **A generic method** adds the same calls for several types.
- **Conjecture draws the length first,** up to `maxCalls`, which is 10 unless you change it. So calls like `Count` don't make most chains short.
- **A call that no chain can have** throws an `ArgumentException`, because the test would pass without ever trying it. That happens when no other call returns its type, or when it leads away from `TResult`.

A database may return rows in any order. When a query doesn't sort, compare the sorted results:

```csharp
public async Task Queries_WorkLikeLinq(IQueryable<Item> table, List<Item> rows)
{
    await Property.ForAllEqual(
        Queries(),
        query => Read(query.Run(rows.AsQueryable())),
        query => Read(query.Run(table)));
}

private static object? Read(object? result) =>
    result is IQueryable rows ? ((IEnumerable)rows).Cast<object?>().OrderBy(row => row?.ToString()) : result;
```

## Check something else than equality

A chain is a value like any other, so it works as a parameter too. This test checks that calls don't change the object that they are made on:

```csharp
public class ImmutabilityTests
{
    [PropertyTest]
    public void Calls_LeaveTheirStartAlone([FromMethod(nameof(Chains))] CallChain<INumbers, INumbers> chain, int[] numbers)
    {
        var start = new SimpleNumbers(numbers);
        var before = start.ToArray().ToList();

        chain.Run(start);

        Assert.Equal(before, start.ToArray());
    }

    private static Strategy<CallChain<INumbers, INumbers>> Chains() =>
        Strategy.CallChains<INumbers, INumbers>(calls => calls
            .Add((INumbers n, int count) => n.Skip(count), Strategy.Integers(0, 6))
            .Add((INumbers n, int count) => n.Take(count), Strategy.Integers(0, 6)));
}
```

## Put a chain in a chain

`Union`, `Concat` and joins take a second query. Generate it with a strategy of its own, and run it on what the call gets:

```csharp
Strategy<CallChain<IQueryable<int>, IQueryable<int>>> parts = Strategy.CallChains<IQueryable<int>, IQueryable<int>>(calls => calls
    .Add((IQueryable<int> q, int n) => q.Where(x => x > n), Strategy.Integers(0, 10))
    .Add((IQueryable<int> q) => q.Distinct()), maxCalls: 3);

Strategy<CallChain<IQueryable<int>, IQueryable<int>>> queries = Strategy.CallChains<IQueryable<int>, IQueryable<int>>(calls => calls
    .Add((IQueryable<int> q, int n) => q.Select(x => x + n), Strategy.Integers(0, 10))
    .Add((IQueryable<int> q, CallChain<IQueryable<int>, IQueryable<int>> other) => q.Union(other.Run(q)), parts));
```

A result that is used twice gets a name in the failure:

```text
step1 = start.Select(x => x + 1); step1.Union(step1.Distinct())
```

## Get the smallest failure

A failing chain shrinks to fewer calls, and to the ones that you added first. So add the simplest calls first.

If you pass a variable or a method instead of a lambda, the failure shows its name. To show something else, set `expression`, with the names of the lambda's parameters:

```csharp
calls.Add((INumbers n, int count) => Helpers.Drop(n, count), Strategy.Integers(0, 6), "n => n.Drop(count)");
```

## Know the limits

- **A bug that needs many specific calls is rare.** With a dozen calls to choose from, only one of hundreds of chains can have the six that it takes. Raise `MaxExamples` to 1,000 or more for such an API, or add fewer calls to each test. `Property.Label` [counts](see-what-was-tested.md#count-a-kind-of-example) how often a call comes up.
- **Which calls are possible depends on their types, and not on values.** When a call is only allowed in some states, such as `Withdraw` with enough money, use a [state machine](test-stateful-systems.md).
- **Both implementations need a type in common** for the first parameter, such as an interface.
- **Two runs share the generated arguments.** If a call changes a list that it gets, the second run gets the changed one. `Property.ForAllEqual` makes a new chain for each implementation.

## See also

- [How to compare old and new code](compare-old-and-new-code.md)
- [How to test stateful systems](test-stateful-systems.md)
- [Reference: `Strategy.CallChains`](../reference/strategies.md#composition-strategies)
