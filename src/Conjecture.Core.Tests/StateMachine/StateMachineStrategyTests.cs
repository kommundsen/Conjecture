// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using Conjecture.Internal;

namespace Conjecture.Core.Tests.StateMachine;

public class StateMachineStrategyTests
{
    // ─── Machines ─────────────────────────────────────────────────────────────

    private sealed class CounterMachine(int limit = int.MaxValue) : IStateMachine<int, string>
    {
        public int Commands { get; private set; }

        public int InitialState()
        {
            return 0;
        }

        IEnumerable<Strategy<string>> IStateMachine<int, string>.Commands(int state)
        {
            return [Strategy.Constant("inc")];
        }

        public int RunCommand(int state, string command)
        {
            Commands++;
            return state + 1;
        }

        public void Invariant(int state)
        {
            if (state > limit)
            {
                throw new InvalidOperationException("over the limit");
            }
        }
    }

    private sealed class EmptyCommandMachine : IStateMachine<int, string>
    {
        public int InitialState()
        {
            return 0;
        }

        public IEnumerable<Strategy<string>> Commands(int state)
        {
            return [];
        }

        public int RunCommand(int state, string command)
        {
            return state;
        }

        public void Invariant(int state) { }
    }

    private sealed class AlwaysFailMachine : IStateMachine<int, string>
    {
        public int InitialState()
        {
            return 0;
        }

        public IEnumerable<Strategy<string>> Commands(int state)
        {
            return [Strategy.Constant("cmd")];
        }

        public int RunCommand(int state, string command)
        {
            return state + 1;
        }

        public void Invariant(int state)
        {
            throw new InvalidOperationException("always fails");
        }
    }

    // ─── Helpers ──────────────────────────────────────────────────────────────

    private static ConjectureData MakeData(ulong seed = 42UL)
    {
        return ConjectureData.ForGeneration(new SplittableRandom(seed));
    }

    // ─── Tests ────────────────────────────────────────────────────────────────

    [Fact]
    public void Strategy_ExtendsStrategyOfStateMachineRun()
    {
        Strategy<StateMachineRun<int>> strategy = new StateMachineStrategy<int, string>(new CounterMachine(), maxSteps: 5);
        Assert.NotNull(strategy);
    }

    [Fact]
    public void Generate_WithEmptyCommandMachine_ReturnsZeroSteps()
    {
        StateMachineStrategy<int, string> strategy = new(new EmptyCommandMachine(), maxSteps: 10);
        var run = strategy.Generate(MakeData());
        Assert.Empty(run.Steps);
    }

    [Fact]
    public void Generate_WithAlwaysFailInvariant_Throws()
    {
        StateMachineStrategy<int, string> strategy = new(new AlwaysFailMachine(), maxSteps: 10);
        Assert.ThrowsAny<Exception>(() => strategy.Generate(MakeData()));
    }

    [Fact]
    public void Generate_InvariantFails_ThrowsItsExceptionAndRunsNothingAfterIt()
    {
        CounterMachine machine = new(limit: 1);
        StateMachineStrategy<int, string> strategy = new(machine, maxSteps: 10);

        var ex = Assert.Throws<InvalidOperationException>((Action)(() => strategy.Generate(MakeData())));

        Assert.Equal("over the limit", ex.Message);
        Assert.Equal(2, machine.Commands);
    }

    [Fact]
    public void Generate_WithMaxStepsZero_ReturnsZeroSteps()
    {
        StateMachineStrategy<int, string> strategy = new(new CounterMachine(), maxSteps: 0);
        var run = strategy.Generate(MakeData());
        Assert.Empty(run.Steps);
    }

    [Fact]
    public void Generate_CommandLabel_IsToStringOfCommand()
    {
        StateMachineStrategy<int, string> strategy = new(new CounterMachine(), maxSteps: 5);
        var run = strategy.Generate(MakeData());
        if (run.Steps.Count > 0)
        {
            // string formatter wraps in quotes; "inc".ToString() goes through FormatterRegistry
            Assert.Contains("inc", run.Steps[0].CommandLabel);
        }
    }

    [Fact]
    public void Generate_InsertsCommandStartSentinelBeforeEachStep()
    {
        StateMachineStrategy<int, string> strategy = new(new CounterMachine(), maxSteps: 5);
        var data = MakeData();
        var run = strategy.Generate(data);
        var sentinelCount = 0;
        foreach (var node in data.IRNodes)
        {
            if (node.Kind == IRNodeKind.CommandStart)
            {
                sentinelCount++;
            }
        }
        Assert.Equal(run.Steps.Count, sentinelCount);
    }

    [Fact]
    public void Generate_CommandStartSentinelHasValueZero()
    {
        StateMachineStrategy<int, string> strategy = new(new CounterMachine(), maxSteps: 5);
        var data = MakeData();
        strategy.Generate(data);
        foreach (var node in data.IRNodes)
        {
            if (node.Kind == IRNodeKind.CommandStart)
            {
                Assert.Equal(0UL, node.Value);
            }
        }
    }

    [Fact]
    public void Generate_StepsAreInExecutionOrder()
    {
        StateMachineStrategy<int, string> strategy = new(new CounterMachine(), maxSteps: 5);
        var run = strategy.Generate(MakeData());
        for (var i = 1; i < run.Steps.Count; i++)
        {
            Assert.True(run.Steps[i].State > run.Steps[i - 1].State);
        }
    }
}