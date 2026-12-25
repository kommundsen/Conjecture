// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

namespace Conjecture.Core.Tests.StateMachine;

public sealed class StateMachineAsyncTests
{
    private const int NoLimit = int.MaxValue;

    /// <summary>A counter that can break at a limit, in a command or in the invariant.</summary>
    private sealed class CounterMachine(int commandLimit = NoLimit, int invariantLimit = NoLimit) : IStateMachineAsync<int, string>
    {
        public int Resets { get; private set; }

        public int Commands { get; private set; }

        public CancellationToken LastToken { get; private set; }

        public async ValueTask<int> InitialState(CancellationToken cancellationToken)
        {
            await Task.Yield();
            Resets++;
            return 0;
        }

        IEnumerable<Strategy<string>> IStateMachineAsync<int, string>.Commands(int state)
        {
            return state < 10 ? [Strategy.Constant("add 1"), Strategy.Constant("add 2")] : [];
        }

        public async ValueTask<int> RunCommand(int state, string command, CancellationToken cancellationToken)
        {
            await Task.Yield();
            Commands++;
            LastToken = cancellationToken;
            var next = state + (command == "add 1" ? 1 : 2);
            return next > commandLimit ? throw new InvalidOperationException("command failed") : next;
        }

        public async ValueTask Invariant(int state, CancellationToken cancellationToken)
        {
            await Task.Yield();
            if (state > invariantLimit)
            {
                throw new InvalidOperationException("invariant failed");
            }
        }
    }

    private static ConjectureSettings Settings()
    {
        return new() { MaxExamples = 50, Seed = 1UL };
    }

    [Fact]
    public async Task ForAll_PassingMachine_ResetsOncePerExample()
    {
        CounterMachine machine = new();

        await Property.ForAll(machine, settings: Settings());

        Assert.Equal(50, machine.Resets);
        Assert.True(machine.Commands > 0);
    }

    [Fact]
    public async Task ForAll_InvariantFails_ReportsTheSmallestStepsAndSeed()
    {
        var ex = await Assert.ThrowsAsync<PropertyFailedException>(
            () => Property.ForAll(new CounterMachine(invariantLimit: 1), settings: Settings()));

        Assert.Contains("  [0] \"add 1\" → state=1", ex.Message);
        Assert.Contains(" ✗[1] \"add 1\" → state=2", ex.Message);
        Assert.DoesNotContain("[2]", ex.Message);
        Assert.Contains("Seed = 0x1", ex.Message);
        Assert.Equal("invariant failed", ex.InnerException?.Message);
    }

    [Fact]
    public async Task ForAll_CommandFails_ReportsTheCommandWithoutAState()
    {
        var ex = await Assert.ThrowsAsync<PropertyFailedException>(
            () => Property.ForAll(new CounterMachine(commandLimit: 1), settings: Settings()));

        Assert.Equal(" ✗[1] \"add 1\"", ex.Message.Split(Environment.NewLine)[^2]);
        Assert.Equal("command failed", ex.InnerException?.Message);
    }

    [Fact]
    public async Task ForAll_MaxStepsZero_RunsNoCommands()
    {
        CounterMachine machine = new();

        await Property.ForAll(machine, maxSteps: 0, Settings());

        Assert.Equal(0, machine.Commands);
    }

    [Fact]
    public async Task ForAll_PassesTheTokenToTheMachine()
    {
        using CancellationTokenSource cts = new();
        CounterMachine machine = new();

        await Property.ForAll(machine, settings: Settings(), cancellationToken: cts.Token);

        Assert.Equal(cts.Token, machine.LastToken);
    }
}
