# How to test stateful systems

Property tests work well for pure functions, but many real systems are stateful: a stack, a queue, a cache, a domain aggregate. For these, the interesting bugs emerge from *sequences of operations*, not from any single input.

Conjecture's stateful testing engine models your system as a state machine and automatically explores command sequences, verifying that an invariant holds after every step.

> [!NOTE]
> For background on why this approach finds bugs that unit tests miss, see [Understanding targeted and stateful testing](../explanation/targeted-testing.md).

## When to use stateful testing

Use `Strategy.StateMachineRuns` when:

- Your system is **stateful** and correctness depends on the order of operations.
- You want to verify a **safety invariant** holds across all reachable states.
- Bugs arise from *interaction between commands*, not from any single input.

For pure functions (sorting, parsing, encoding), a regular `[PropertyTest]` test is simpler and faster.

## Implement `IStateMachine<TState, TCommand>`

### 1. Define state and commands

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

### 2. Implement the machine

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

### 3. Write the property test

All examples use the same machine, so keep what changes in the state and not in fields. Expose the machine as an `IStrategyProvider<T>` and use `[From<T>]`:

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

The engine generates random command sequences (up to `maxSteps`), calls `RunCommand` for each command, and asserts `Invariant` after every step.

## Restrict commands based on state

`Commands(TState state)` receives the current state, so you can prevent commands that don't apply:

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

State-dependent `Commands` also prevents unrelated errors (like `InvalidOperationException` from popping an empty stack) from obscuring the real invariant violation you're testing for.

Each strategy is as likely as the others. If one command should run more often, return a single `OneOf` with weights, such as `Strategy.OneOf((9, push), (1, pop))`.

If `Commands` returns an empty sequence, the engine stops generating further steps and moves on to the next run.

## Test a service or a database

When commands need `await`, implement `IStateMachineAsync<TState, TCommand>` instead. It has the same members, and `Property.ForAll` runs it:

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

`InitialState` runs once per example, so reset the system there. When a command or the invariant fails, the message lists the smallest sequence of commands that still fails.

To find races between concurrent calls to the service, see [How to find race conditions](find-race-conditions.md).

## Read the failure output

The message lists the smallest sequence of commands that still fails, with the state after each one:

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

`✗` marks the command after which the invariant failed, or the command that threw. A failure in the test body itself has no `✗`, because all commands succeeded.

States are easier to read when the type overrides `ToString`.

## Reproduce a specific sequence

Every failure is tied to a seed, shown in the failure message. Pin it to replay deterministically:

```csharp
[PropertyTest(Seed = 0x499602D2)]
public void Stack_InvariantHoldsForAllCommandSequences(
    [From<StackMachineProvider>] StateMachineRun<StackState> run)
{
    // Replays the exact same sequence every run.
}
```

Remove the seed once the bug is fixed so the property resumes random exploration.
