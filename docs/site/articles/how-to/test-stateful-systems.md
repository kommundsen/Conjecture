# How to test stateful systems

A stack, a cache or a shopping cart can work for each call alone, and fail for some calls in a row. Describe it as a state machine, and Conjecture tries random commands and checks a rule, the `Invariant`, after each one.

## Write the state machine

Start with the state and the commands:

```csharp
// Immutable state snapshot
public readonly record struct StackState(Stack<int> Items, int ModelCount);

// Commands: abstract class hierarchy
public abstract class StackCommand
{
    public sealed class Push(int value) : StackCommand
    {
        public int Value { get; } = value;
        public override string ToString() => $"Push({Value})";
    }

    public sealed class Pop : StackCommand
    {
        public override string ToString() => "Pop";
    }
}
```

`ModelCount` is what the count should be. The machine says which commands there are, what they do, and what must always be true:

```csharp
public sealed class StackMachine : IStateMachine<StackState, StackCommand>
{
    public StackState InitialState() => new(new Stack<int>(), ModelCount: 0);

    public IEnumerable<Strategy<StackCommand>> Commands(StackState state)
    {
        yield return Strategy.Integers<int>(0, 9)
            .Select(n => (StackCommand)new StackCommand.Push(n));
        yield return Strategy.Constant((StackCommand)new StackCommand.Pop());
    }

    public StackState RunCommand(StackState state, StackCommand cmd)
    {
        if (cmd is StackCommand.Push push)
        {
            var items = new Stack<int>(state.Items.Reverse());
            items.Push(push.Value);
            return new(items, state.ModelCount + 1);
        }

        if (state.Items.Count == 0)
        {
            return state; // Pop on empty stack is a no-op
        }

        var popped = new Stack<int>(state.Items.Reverse());
        popped.Pop();
        return new(popped, state.ModelCount - 1);
    }

    public void Invariant(StackState state)
    {
        if (state.ModelCount != state.Items.Count)
        {
            throw new InvalidOperationException(
                $"ModelCount {state.ModelCount} != Items.Count {state.Items.Count}");
        }
    }
}
```

All examples use the same machine, so keep what changes in the state and not in fields.

## Write the test

```csharp
public sealed class StackMachineProvider : IStrategyProvider<StateMachineRun<StackState>>
{
    public Strategy<StateMachineRun<StackState>> Create()
        => Strategy.StateMachineRuns(new StackMachine(), maxSteps: 100);
}

[PropertyTest]
public void Stack_InvariantHoldsForAllCommandSequences(
    [From<StackMachineProvider>] StateMachineRun<StackState> run)
{
    // The engine verified Invariant(state) after every command.
    // Add extra post-run assertions here if needed.
}
```

A run has at most `maxSteps` commands. It has already been checked when the test gets it, so the body can be empty.

## Restrict commands based on state

`Commands` gets the current state. Leave out commands that make no sense there:

```csharp
public IEnumerable<Strategy<StackCommand>> Commands(StackState state)
{
    // Push is always available
    yield return Strategy.Integers<int>(0, 9)
        .Select(n => (StackCommand)new StackCommand.Push(n));

    // Pop is only offered when the stack is non-empty
    if (state.Items.Count > 0)
    {
        yield return Strategy.Constant((StackCommand)new StackCommand.Pop());
    }
}
```

- Each command is as likely as the others. To change that, return one `OneOf` with weights, such as `Strategy.OneOf((9, push), (1, pop))`.
- If there are no commands, the run ends.

## Test a service or a database

When commands need `await`, implement `IStateMachineAsync<TState, TCommand>`, and run it with `Property.ForAll`:

```csharp
public sealed class CartMachine(CartClient client) : IStateMachineAsync<int, string>
{
    public async ValueTask<int> InitialState(CancellationToken cancellationToken)
    {
        await client.ClearAsync(cancellationToken);
        return 0;
    }

    public IEnumerable<Strategy<string>> Commands(int state)
    {
        yield return Strategy.Constant("add");
        if (state > 0)
        {
            yield return Strategy.Constant("remove");
        }
    }

    public async ValueTask<int> RunCommand(int state, string command, CancellationToken cancellationToken)
    {
        if (command == "add")
        {
            await client.AddAsync(cancellationToken);
            return state + 1;
        }

        await client.RemoveAsync(cancellationToken);
        return state - 1;
    }

    public async ValueTask Invariant(int state, CancellationToken cancellationToken)
    {
        Assert.Equal(state, await client.CountAsync(cancellationToken));
    }
}

[Fact]
public Task Cart_CountMatchesTheModel()
{
    return Property.ForAll(new CartMachine(client), maxSteps: 20);
}
```

`InitialState` runs once for each example, so reset the system there.

To find bugs with calls at the same time, see [How to find race conditions](find-race-conditions.md).

## Read the failure

The message has the shortest list of commands that fails, with the state after each one:

```text
Falsifying example found after 12 examples (shrunk 7 times)
run = 2 steps
  [0] Push(0) → state=StackState { Items = [0], ModelCount = 1 }
 ✗[1] Pop → state=StackState { Items = [], ModelCount = 1 }
Reproduce with: [PropertyTest(Seed = 0x499602D2)]
System.InvalidOperationException: ModelCount 1 != Items.Count 0
Before shrinking:
...
```

`✗` marks the command after which the rule was broken, or the one that threw. If the test body itself failed, there is no `✗`.

If a state is hard to read, override its `ToString`.

To run the same commands again, [use the seed](reproduce-a-failure.md).
