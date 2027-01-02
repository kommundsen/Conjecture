# How to find timing bugs in async code

Some bugs only show when things happen in an unusual order: a click arrives after the page was drawn again, or a reply comes after the timeout. Delays and a busy machine find them by luck. Instead, let the test decide the order, and let Conjecture generate it.

## Let the test decide what goes on

Put this class in your test project. Code that calls `Point` stops there until the test lets it go on:

```csharp
using System.Collections.Concurrent;
using System.Diagnostics;

/// <summary>
/// Takes one place for each number in order. Set configureAwaitFalse for code that uses ConfigureAwait(false),
/// such as a library or HttpClient.
/// </summary>
public sealed class Interleaving(IReadOnlyList<int> order, bool configureAwaitFalse = false)
{
    // Shared by all: an AsyncLocal for each one makes a loop of many slower.
    private static readonly AsyncLocal<Interleaving?> Running = new(Moved);

    private readonly List<(string Name, TaskCompletionSource Source)> waiting = [];
    private readonly Ready ready = new();
    private int turn;
    private int home; // the thread of Run
    private int elsewhere; // how many other threads run some of the work now
    private bool wentElsewhere;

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
    public void Run(params IEnumerable<Func<Task>> work)
    {
        var context = SynchronizationContext.Current;
        SynchronizationContext.SetSynchronizationContext(ready); // so that await comes back to this thread
        home = Environment.CurrentManagedThreadId;
        var outer = Running.Value;
        Running.Value = this;
        try
        {
            var all = Task.WhenAll(work.Select(static start => start()).ToArray());
            // Unsafe, so that this line of Run doesn't count as work of yours in another thread.
            all.ConfigureAwait(false).GetAwaiter().UnsafeOnCompleted(() => ready.Post(static _ => { }, null));
            while (true)
            {
                while (ready.Work.TryTake(out var next))
                {
                    GoOn(next);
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
                else
                {
                    GoOn(WaitForOtherThreads());
                }
            }

            all.GetAwaiter().GetResult();
        }
        finally
        {
            Running.Value = outer;
            SynchronizationContext.SetSynchronizationContext(context);
            if (wentElsewhere)
            {
                Log.Add(OtherThreadHint());
                wentElsewhere = false;
            }
        }
    }

    private void GoOn(Action next)
    {
        if (configureAwaitFalse)
        {
            SynchronizationContext.SetSynchronizationContext(null);
        }

        next();
        SynchronizationContext.SetSynchronizationContext(ready);
    }

    private Action WaitForOtherThreads()
    {
        var waited = Stopwatch.StartNew();
        Action? next;
        while (!ready.Work.TryTake(out next, 10))
        {
            // Wait longer while another thread still has something to do.
            var busy = Volatile.Read(ref elsewhere) > 0 || ThreadPool.PendingWorkItemCount > 0;
            if (waited.ElapsedMilliseconds >= (busy ? 1000 : 100))
            {
                var hint = wentElsewhere ? " " + OtherThreadHint() : "";
                throw new InvalidOperationException("Something waits for more than Point. Order so far: " + string.Join(", ", Log) + hint);
            }
        }

        return next;
    }

    private string OtherThreadHint()
    {
        var advice = configureAwaitFalse ? "false. If that says to try true, the code can't be fully controlled" : "true";
        return $"(some code went on in another thread: try configureAwaitFalse: {advice})";
    }

    private static void Moved(AsyncLocalValueChangedArgs<Interleaving?> change)
    {
        if (change.ThreadContextChanged && change.PreviousValue != change.CurrentValue)
        {
            change.PreviousValue?.CountElsewhere(-1);
            change.CurrentValue?.CountElsewhere(1);
        }
    }

    private void CountElsewhere(int threads)
    {
        if (Environment.CurrentManagedThreadId != home)
        {
            Interlocked.Add(ref elsewhere, threads);
            wentElsewhere = true;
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

        public override void Post(SendOrPostCallback d, object? state)
        {
            Work.Add(() => d(state));
        }
    }
}
```

### Code with `ConfigureAwait(false)`

Libraries use `ConfigureAwait(false)`, and so does `HttpClient` inside. For such code, write `new Interleaving(order, configureAwaitFalse: true)`. Without it, `Run` can let the next place go on before that code ran, and the test fails for a bug that isn't there.

When correct code fails, check this setting first. Put `Log` in the message of each assertion: when code went on in another thread, its last line says which value to try. An exception that your code throws inside `Run` doesn't show that line.

Leave it out for other code. With it, code that waits for a `SemaphoreSlim`, or for a `TaskCompletionSource` with `RunContinuationsAsynchronously`, can go on in another thread after the first place.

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

With `HttpClient`, [set `configureAwaitFalse`](#code-with-configureawaitfalse), and let the code take an `HttpMessageHandler`:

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

When code hangs, each failing example takes 0.1 seconds or more, and Conjecture runs many to look for the smallest one and for other bugs. `[PropertyTest(ReportMultipleBugs = false)]` skips the other bugs, which can make such a test several times faster.

A failure can still have steps that don't matter. `order[turn] % waiting.Count` can pick another place when the shrinker removes a step, so it often has to keep the step. `Math.Min(order[turn], waiting.Count - 1)` changes less and gave shorter failures in a trial. It picks the last place more often, though, and can find a bug less often.

`Run` can be called more than once. To check what happens after the first round, such as whether the next click still works, add `net.Run(() => page.Click(net));` before the assertion. It goes on with the numbers that are left.

To try more, generate how many clicks and redraws there are too. They then shrink to the fewest that fail.

## Without await

If each step is an ordinary call, you don't need the class above. Write a [state machine](test-stateful-systems.md) with one command for each thing that can happen. Make "click is sent" and "click arrives" two commands, so that other commands can come between them. The failure is then a short list of steps.

## Limits

- The test only generates the order at `Point`. For other things, such as a real `Task.Delay` or I/O, `Run` waits 0.1 seconds, or 1 second while other threads are busy, and then stops with "Something waits for more than Point" and the order so far. What it waited for gets no generated order.
- Code that goes on in another thread can give another order for the same list. That happens with `ReadAllAsync` of a channel, and can happen with `SemaphoreSlim` when `configureAwaitFalse` is set.
- Code that has both `ConfigureAwait(false)` and `RunContinuationsAsynchronously` can't be controlled fully with either setting.
- Work that never ends, such as a loop that polls, makes `Run` go on forever.
- A browser test or a real server can't be controlled this way.
- For threads that share data, [find race conditions](find-race-conditions.md) instead.
