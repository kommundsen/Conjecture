# How to test clean-up after failures

A network can fail and a user can cancel, at any call. `Property.ForAllFaults` checks that your code leaves nothing half done when that happens. It runs the test once without a fault. Then it runs it again for each call that can fail, with a fault at that call.

## Write the test

This service saves orders one by one, and removes them again when something goes wrong:

```csharp
public interface IStore
{
    Task Add(int order, CancellationToken cancellationToken);

    Task Remove(int order, CancellationToken cancellationToken);
}

public sealed class OrderService(IStore store)
{
    public async Task Save(IReadOnlyList<int> orders, CancellationToken cancellationToken)
    {
        List<int> added = [];
        try
        {
            foreach (var order in orders)
            {
                await store.Add(order, cancellationToken);
                added.Add(order);
            }
        }
        catch
        {
            foreach (var order in added)
            {
                await store.Remove(order, cancellationToken);
            }

            throw;
        }
    }
}
```

The test uses a fake store that keeps the orders in a list. As a real one does, it throws when the token is cancelled:

```csharp
public sealed class FakeStore : IStore
{
    public List<int> Orders { get; } = [];

    public Task Add(int order, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Orders.Add(order);
        return Task.CompletedTask;
    }

    public Task Remove(int order, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Orders.Remove(order);
        return Task.CompletedTask;
    }
}

public class OrderServiceTests
{
    [PropertyTest]
    public async Task Save_IsAllOrNothing(List<int> orders)
    {
        await Property.ForAllFaults(async faults =>
        {
            FakeStore store = new();
            OrderService service = new(faults.Wrap<IStore>(store));

            var saved = await faults.Run(() => service.Save(orders, faults.CancellationToken));

            Assert.Equal(saved ? orders.Count : 0, store.Orders.Count);
        });
    }
}
```

- **`faults.Wrap`** makes an object whose calls can fail. Check the fake itself afterwards, not the wrapped object.
- **`faults.Run`** runs the code under test. It returns `false` if the code threw after the fault. Calls fail only inside of it, so the test can use wrapped objects before and after it. Await it. If it throws and the test still passes, `ForAllFaults` fails and says so.
- **`faults.CancellationToken`** is cancelled right before a call in some runs, and right after it in others. If the test doesn't use it, nothing is cancelled.

Make every object inside the function, because it runs many times. Don't change the generated values there.

## Read the failure

```text
orders = [0, 0]
Fails when cancelled right before IStore.Add:
Calls:
  1. IStore.Add
  2. IStore.Add  <-- cancelled before it
  3. IStore.Remove
```

The service passes the cancelled token to `Remove`, so the first order stays in the store. Clean-up needs `CancellationToken.None`.

## When the code should throw

`faults.Run` hides only an exception that comes after a fault. If the code should throw without one too, catch that inside of `faults.Run`:

```csharp
await Property.ForAllFaults(async faults =>
{
    OrderService service = new(faults.Wrap<IStore>(new FakeStore()));
    await faults.Run(async () => await Assert.ThrowsAsync<OperationCanceledException>(() => service.Save([1], new CancellationToken(canceled: true))));
});
```

## Say what must be true

Code can handle a failure in different ways, so the test has to say what is right:

| The code should | Check |
|---|---|
| save everything or nothing | `Assert.Equal(saved ? orders.Count : 0, store.Orders.Count)` |
| never report success wrongly | `Assert.True(!saved \|\| store.Orders.Count == orders.Count)` |
| release its lock | `Assert.Equal(1, gate.CurrentCount)` |
| work again afterwards | call it a second time, after `faults.Run` and with `CancellationToken.None` |

A few problems need no check. The test fails when:

- a connection, transaction or stream that a wrapped object returned isn't disposed after a fault, but is disposed without one
- the code throws a `NullReferenceException`, `IndexOutOfRangeException` or `InvalidCastException` after a fault
- a run doesn't end, for example because a lock was never released. It gets 10 seconds, plus ten times as long as the run without a fault
- no call could fail in any example, for example because `faults.Wrap` is missing

## Choose what goes wrong

A failing call throws an `IOException`. If your code catches another type, pass that one:

```csharp
await Property.ForAllFaults(
    async faults =>
    {
        PriceService service = new(faults.Wrap<IPriceApi>(new FakePriceApi()));
        Assert.True(await faults.Run(() => service.GetPrice(1)));
    },
    new FaultOptions { Exception = () => new HttpRequestException() });
```

A connection can also break after the server did its work, so that only the answer is lost. Most code can't undo that, so it isn't tried by default. Use it for code that must be safe to run twice:

```csharp
await Property.ForAllFaults(
    async faults =>
    {
        FakeBank bank = new();
        PaymentService service = new(faults.Wrap<IBank>(bank));
        await faults.Run(() => service.Pay(100));
        Assert.True(bank.Payments.Count <= 1);
    },
    new FaultOptions { Kinds = FaultKinds.Default | FaultKinds.LostAnswers });
```

## Classes that can't be wrapped

`faults.Wrap` works for interfaces and for `Stream`. It can't wrap classes, such as `HttpClient`, `DbConnection` and `DbContext`, or delegates. Call `faults.Point` where they can fail instead. For `HttpClient`, that is a handler:

```csharp
public sealed class FaultyHandler(Faults faults) : HttpMessageHandler
{
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        faults.Point($"{request.Method} {request.RequestUri}");
        cancellationToken.ThrowIfCancellationRequested();
        return Task.FromResult(new HttpResponseMessage());
    }
}
```

For EF Core, call it in a `DbCommandInterceptor`. For a function, call it in the lambda: `key => { faults.Point("load"); return Load(key); }`.

Some interfaces can't be wrapped either, and `faults.Wrap` says so:

- one with a method that takes or returns a `Span<T>`, or another `ref struct`
- one with a method that returns a reference, such as `ref int Find()`
- one with an `init` property

Write a class that implements the interface, passes each call on, and calls `faults.Point` first:

```csharp
public interface IFile
{
    void Write(ReadOnlySpan<byte> data);
}

public sealed class FaultyFile(IFile inner, Faults faults) : IFile
{
    public void Write(ReadOnlySpan<byte> data)
    {
        faults.Point("IFile.Write");
        inner.Write(data);
    }
}
```

When a wrapped object returns such an interface, it isn't wrapped. Its calls don't fail, and the test doesn't notice if it isn't disposed.

## Skip a bug that you know

`Property.KnownBug` [skips a bug](find-several-bugs.md#skip-a-bug-that-you-know) that you can't fix yet. After a fault that fails because of it, the example goes on with the next call:

```csharp
Property.KnownBug("#125: undo is cancelled too", exception => exception.Message.StartsWith("Fails when cancelled right before IStore.Add"));
```

Call it in the property, before `Property.ForAllFaults`. The function gets the message as shown above, and then the exception inside it, such as the one of an assertion. In a plain test without generated values, `Property.KnownBug` does nothing.

## Know the limits

- **One fault in each run.** The clean-up itself doesn't fail on top of it.
- **Properties, `Close` and `Dispose` never fail,** because hardly any code can handle that.
- **Cancelling happens at calls,** and not in the middle of waiting for one.
- **Returned objects are wrapped too,** if the return type is an interface or `Stream`. Code that casts one to its class gets an `InvalidCastException`. Collections, queries and the types in `System`, apart from `IDisposable` and `IAsyncDisposable`, stay as they are.
- **Many calls take many runs.** With 10 calls, each example runs about 11 times, or 33 times with cancellation. Above 100 calls, some of the later ones are skipped. For a real database, lower `MaxExamples`.

## See also

- [How to test stateful systems](test-stateful-systems.md)
- [How to find race conditions](find-race-conditions.md)
