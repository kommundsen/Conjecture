# How to find timing bugs in async code

Some bugs only show when things happen in an unusual order: a click arrives after the page was drawn again, or a reply comes after the timeout. Delays and a busy machine find them by luck. Instead, let the test decide the order, and let Conjecture generate it.

## Let the test decide what goes on

Put this class in your test project. Code that calls `Point` stops there until the test lets it go on:

```csharp
using System.Collections.Concurrent;

public sealed class Interleaving(IReadOnlyList<int> order)
{
    private readonly List<(string Name, TaskCompletionSource Source)> waiting = [];
    private readonly Ready ready = new();
    private int turn;

    /// <summary>The places in the order they went on.</summary>
    public List<string> Log { get; } = [];

    /// <summary>Waits here until it is this place's turn.</summary>
    public Task Point(string name)
    {
        TaskCompletionSource source = new();
        lock (waiting)
        {
            waiting.Add((name, source));
        }

        ready.Post(static _ => { }, null); // wakes Run, if this comes from another thread
        return source.Task;
    }

    /// <summary>
    /// Starts the work, and lets one waiting place at a time go on. 0, or no more numbers, takes the one that has waited longest.
    /// </summary>
    public void Run(params Func<Task>[] work)
    {
        var context = SynchronizationContext.Current;
        SynchronizationContext.SetSynchronizationContext(ready); // so that await comes back to this thread
        try
        {
            var all = Task.WhenAll(work.Select(static start => start()).ToArray());
            all.ContinueWith(_ => ready.Post(static _ => { }, null), TaskScheduler.Default);
            while (true)
            {
                while (ready.Work.TryTake(out var next))
                {
                    next();
                }

                if (TakeTurn() is { } source)
                {
                    SynchronizationContext.SetSynchronizationContext(null); // so that ConfigureAwait(false) goes on at once
                    source.SetResult();
                    SynchronizationContext.SetSynchronizationContext(ready);
                }
                else if (all.IsCompleted)
                {
                    break;
                }
                else if (ready.Work.TryTake(out var late, TimeSpan.FromSeconds(1)))
                {
                    late();
                }
                else
                {
                    throw new InvalidOperationException("Something waits for more than Point.");
                }
            }

            all.GetAwaiter().GetResult();
        }
        finally
        {
            SynchronizationContext.SetSynchronizationContext(context);
        }
    }

    private TaskCompletionSource? TakeTurn()
    {
        lock (waiting)
        {
            if (waiting.Count == 0)
            {
                return null;
            }

            var next = turn < order.Count ? order[turn] % waiting.Count : 0;
            turn++;
            var (name, source) = waiting[next];
            waiting.RemoveAt(next);
            Log.Add(name);
            return source;
        }
    }

    // What await has made ready to go on, in the order it became ready.
    private sealed class Ready : SynchronizationContext
    {
        public BlockingCollection<Action> Work { get; } = [];

        public override void Post(SendOrPostCallback d, object? state) => Work.Add(() => d(state));
    }
}
```

## Wait where the real thing takes time

Here a button gets a new handler each time the page is drawn, and a click for an old handler is ignored. The stand-in for the page waits where the real one sends something over the network:

```csharp
public sealed class Page
{
    private int handler = 1;
    private int handlerInBrowser = 1;

    public int Started { get; private set; }

    public async Task Click(Interleaving net)
    {
        var pressed = handlerInBrowser;
        await net.Point("click arrives");
        if (pressed == handler)
        {
            Started++;
        }
    }

    public async Task Redraw(Interleaving net)
    {
        await net.Point("page is drawn again");
        var drawn = ++handler;
        await net.Point("new page arrives");
        handlerInBrowser = drawn;
    }
}
```

Keep as much of the real code as you can, and replace only what takes time, such as the network. A bug can hide in the code that you would otherwise leave out.

Messages on one connection arrive in the order they were sent. If each message had a `Point` of its own, the test could swap them and fail for a bug that can't happen. Give each direction a queue, with one `Point` for its next message:

```csharp
/// <summary>Messages in one direction. Each Point lets the oldest one arrive, whoever sent it.</summary>
public sealed class Connection(Interleaving net, string name)
{
    private readonly Queue<Action> sent = [];

    public async Task Send(Action arrive)
    {
        sent.Enqueue(arrive);
        await net.Point(name);
        sent.Dequeue()();
    }
}
```

Make one for each direction. `Send` takes what happens when the message arrives, such as `toServer.Send(() => server.Click(pressed))`, where `server` is your own object.

The stand-in must treat something that comes late as the real thing does. Check that in its code or documentation, because the test can only find what the stand-in does.

## Code that opens its own connection

The test can't decide when a connection that the code opens itself delivers something. Let the code get it from outside, and pass a stand-in that waits at `Point`.

With `HttpClient`, let the code take an `HttpMessageHandler`:

```csharp
public sealed class SlowServer(Interleaving net, Func<HttpRequestMessage, HttpResponseMessage> answer) : HttpMessageHandler
{
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        await net.Point("request arrives at " + request.RequestUri);
        var response = answer(request);
        await net.Point("response arrives from " + request.RequestUri);
        return response;
    }
}
```

The test passes `new HttpClient(new SlowServer(net, answer))`, or the handler alone, to the code. For a socket or another protocol, put an interface of your own around the few calls that the code makes, and pass a function that opens one.

## Generate the order

```csharp
public class PageTests
{
    [PropertyTest]
    public void Click_IsNeverLost([FromMethod(nameof(Order))] List<int> order)
    {
        Page page = new();
        Interleaving net = new(order);

        net.Run(() => page.Click(net), () => page.Redraw(net));

        Assert.True(page.Started == 1, "Lost after: " + string.Join(", ", net.Log));
    }

    private static Strategy<List<int>> Order() => Strategy.Lists(Strategy.Integers(0, 9), maxSize: 30);
}
```

It fails, and the message shows the order:

```text
order = [1]
Xunit.Sdk.TrueException: Lost after: page is drawn again, click arrives, new page arrives
```

Each number picks which of the waiting places goes on. Conjecture makes the list shorter and the numbers smaller, so the failure has few changes from "first come, first served". Nothing waits for real, so the test is fast, and the same list gives the same order again.

A failure can still have steps that don't matter. `order[turn] % waiting.Count` can pick another place when the shrinker removes a step, so it often has to keep the step. `Math.Min(order[turn], waiting.Count - 1)` changes less and gave shorter failures in a trial. It picks the last place more often, though, and can find a bug less often.

`Run` can be called more than once. To check what happens after the first round, such as whether the next click still works, add `net.Run(() => page.Click(net));` before the assertion. It goes on with the numbers that are left.

To try more, generate how many clicks and redraws there are too. They then shrink to the fewest that fail.

## Without await

If each step is an ordinary call, you don't need the class above. Write a [state machine](test-stateful-systems.md) with one command for each thing that can happen. Make "click is sent" and "click arrives" two commands, so that other commands can come between them. The failure is then a short list of steps.

## Limits

- The test only generates the order at `Point`. `Run` waits up to 1 second for other things, such as a real `Task.Delay` or I/O, and then stops with "Something waits for more than Point". What it waited for gets no generated order.
- `ConfigureAwait(false)`, also inside .NET's own `ReadAllAsync` of a channel, can let code go on in another thread. The same list can then give another order.
- Work that never ends, such as a loop that polls, makes `Run` go on forever.
- A browser test or a real server can't be controlled this way.
- For threads that share data, [find race conditions](find-race-conditions.md) instead.
