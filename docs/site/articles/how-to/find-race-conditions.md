# How to find race conditions

`Property.ForAllParallel` runs random commands on two threads against one object. Then it runs the same commands one at a time on a new object, in every order that could have happened. If no order gives the same answers, the test fails and shows the smallest set of commands that it found.

You don't write down what the answers should be. The type under test gives them itself.

## Write the test

This stock checks the count and lowers it in two steps, so two threads can both take the last item:

```csharp
public sealed class Stock(int count)
{
    public int Count => count;

    public bool TryReserve(int amount)
    {
        if (count < amount)
        {
            return false;
        }

        count -= amount;
        return true;
    }
}
```

Describe the commands, and how to run one:

```csharp
public abstract record StockCommand;

public sealed record Reserve(int Amount) : StockCommand;

public sealed record ReadCount : StockCommand;

[DefaultStrategy]
public class Reservations : IStrategyProvider<Reserve>
{
    public Strategy<Reserve> Create() => Strategy.For<Reserve>(c => c.Override(x => x.Amount, Strategy.Integers(1, 5)));
}

public class StockTests
{
    [Fact]
    public async Task Stock_IsThreadSafe()
    {
        await Property.ForAllParallel(
            () => new Stock(5),
            Strategy.For<StockCommand>(),
            (stock, command) => command switch
            {
                Reserve reserve => stock.TryReserve(reserve.Amount),
                _ => stock.Count,
            });
    }
}
```

- `create` makes a new object each time. An object that is `IDisposable` or `IAsyncDisposable` is disposed after each run.
- `run` returns the answer of the command, or `null` if it has none. Include commands that read, because they show damage that the others don't.

An exception is an answer too, so a command may throw. The test only fails if no order throws the same type of exception at that place.

## Read the failure

```text
Falsifying example found after 19 examples
Shrunk 9 times from original
Two threads ran these commands, and no order of them gives the same answers one at a time:
  thread A  Reserve { Amount = 1 } → true
  thread B  Reserve { Amount = 1 } → true
  after     ReadCount { } → 4
One at a time, they give:
  B: Reserve { Amount = 1 }, A: Reserve { Amount = 1 }, ReadCount { } → 3, not 4
  A: Reserve { Amount = 1 }, B: Reserve { Amount = 1 }, ReadCount { } → 3, not 4
Reproduce with: new ConjectureSettings { Seed = 0x70A8178B4871AD58 }
The seed repeats the commands but not their timing, so the test can pass with it.
```

Both threads reserved an item, and the count went down by one. One at a time, it goes down by two.

The seed repeats the commands but not their timing. Run the test a few times to see if a fix works.

## Test a service or a database

When commands need `await`, use the overload that passes a `CancellationToken`:

```csharp
await Property.ForAllParallel(
    async token =>
    {
        await client.ClearAsync(token);
        return client;
    },
    Strategy.For<CartCommand>(),
    async (cart, command, token) => command switch
    {
        AddItem add => await cart.AddAsync(add.Id, token),
        _ => await cart.CountAsync(token),
    },
    settings: new ConjectureSettings { MaxExamples = 20 });
```

`create` runs before each parallel run and before each order, so reset the service there. A slow service gets one parallel run per example. Set `MaxExamples` to what the time allows.

## Limits

- A pass doesn't prove that there is no race. It only says that none showed up in this run.
- A busy machine finds fewer races. If a race matters, run its test on its own, without other tests in parallel.
- Bugs that also happen on one thread stay hidden. Find those with a [state machine](test-stateful-systems.md).
- Commands must not wait for each other. For a channel, test `TryRead` and not `ReadAsync`. If nothing finishes for 10 seconds, or for `Deadline` when it is set, the test fails and lists the commands that still ran.
- Answers must be repeatable. Leave out random values and times. Answers are compared with `Equals`, and collections by their elements.

For async code where the order of events matters, [let the test decide the order](find-timing-bugs.md). For code where you can't add the places to wait, [Coyote](https://microsoft.github.io/coyote/) can control and replay the order.

## See also

- [How to test stateful systems](test-stateful-systems.md)
- [Reference: Settings](../reference/settings.md)
