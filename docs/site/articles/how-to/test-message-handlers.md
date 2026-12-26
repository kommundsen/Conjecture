# How to test message handlers

Most message queues deliver a message at least once, and don't promise the order. A handler must therefore cope with messages that arrive twice or late. Those cases are hard to think of one by one, and easy to generate.

The examples use a handler that keeps the stock of a shop:

```csharp
public record StockChanged(int MessageId, int Amount);

public sealed class StockHandler
{
    private readonly HashSet<int> handled = [];

    public long Stock { get; private set; }

    public void Handle(StockChanged message)
    {
        if (handled.Add(message.MessageId))
        {
            Stock += message.Amount;
        }
    }
}
```

## Test that repeated messages change nothing

```csharp
public class RepeatedMessageTests
{
    [PropertyTest]
    public void Handle_EveryMessageTwice_GivesTheSameStock(List<int> amounts)
    {
        var messages = amounts.Select((amount, id) => new StockChanged(id, amount)).ToList();

        Assert.Equal(StockAfter(messages), StockAfter([.. messages, .. messages]));
    }

    private static long StockAfter(IEnumerable<StockChanged> messages)
    {
        StockHandler handler = new();
        foreach (var message in messages)
        {
            handler.Handle(message);
        }

        return handler.Stock;
    }
}
```

Without the check on `MessageId`, this fails with one message, `amounts = [-1]`.

## Test that the order doesn't matter

`Compose` can shuffle the messages. Let Conjecture choose every position, instead of `Random`, so that a failure can be repeated and gets smaller:

```csharp
public class MessageOrderTests
{
    private static readonly Strategy<(List<StockChanged> Sent, List<StockChanged> Received)> Deliveries = Strategy.Compose(context =>
    {
        var sent = context.Generate(Strategy.Lists(Strategy.Integers(-5, 5), maxSize: 8))
            .Select((amount, id) => new StockChanged(id, amount))
            .ToList();

        List<StockChanged> received = [];
        foreach (var message in sent)
        {
            received.Insert(context.Generate(Strategy.Integers(0, received.Count)), message);
        }

        return (sent, received);
    });

    [Fact]
    public Task Handle_OtherOrder_GivesTheSameStock()
    {
        return Property.ForAll(Deliveries, delivery =>
        {
            StockHandler inOrder = new();
            delivery.Sent.ForEach(inOrder.Handle);
            StockHandler shuffled = new();
            delivery.Received.ForEach(shuffled.Handle);

            Assert.Equal(inOrder.Stock, shuffled.Stock);
        });
    }
}
```

If the order does matter for your handler, for example because the last price wins, give the messages a version and test that an older version never replaces a newer one.

## Test a handler that fails halfway

After an error the queue delivers the message again. Let the store fail at a generated moment, handle the message once more, and compare the result with a run without errors:

```csharp
public sealed class FlakyStore(int failAtWrite)
{
    private int writes;

    public HashSet<int> Handled { get; } = [];

    public long Stock { get; private set; }

    public void Save(StockChanged message)
    {
        if (writes++ == failAtWrite)
        {
            throw new TimeoutException();
        }

        // One transaction: both changes, or neither.
        if (Handled.Add(message.MessageId))
        {
            Stock += message.Amount;
        }
    }
}

public class RetryTests
{
    [PropertyTest]
    public void Save_FailsOnce_EndsWithTheSameStock(List<int> amounts, [StrategyRange(0, 10)] int failAtWrite)
    {
        FlakyStore store = new(failAtWrite);
        foreach (var message in amounts.Select((amount, id) => new StockChanged(id, amount)))
        {
            try
            {
                store.Save(message);
            }
            catch (TimeoutException)
            {
                store.Save(message);
            }
        }

        Assert.Equal(amounts.Sum(amount => (long)amount), store.Stock);
    }
}
```

## See also

- [How to test stateful systems](test-stateful-systems.md), for handlers where each step depends on the state
