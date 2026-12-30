// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using Conjecture.Internal;

namespace Conjecture.Core.Tests.StateMachine;

public class GenerateStateMachineTests
{
    private sealed class CounterMachine : IStateMachine<int, string>
    {
        public int InitialState()
        {
            return 0;
        }

        public IEnumerable<Strategy<string>> Commands(int state)
        {
            return [Strategy.Constant("inc")];
        }

        public int RunCommand(int state, string command)
        {
            return state + 1;
        }

        public void Invariant(int state) { }
    }

    private static ConjectureData MakeData(ulong seed = 42UL)
    {
        return ConjectureData.ForGeneration(new SplittableRandom(seed));
    }

    [Fact]
    public void StateMachine_ReturnsStrategyOfStateMachineRun()
    {
        var strategy = Strategy.StateMachineRuns(new CounterMachine());
        Assert.NotNull(strategy);
    }

    [Fact]
    public void StateMachine_DefaultMaxSteps_GeneratesRun()
    {
        var strategy = Strategy.StateMachineRuns(new CounterMachine());
        var run = strategy.Generate(MakeData());
        Assert.NotNull(run);
    }

    [Fact]
    public void StateMachine_WithMaxStepsBound_StepsDoNotExceedBound()
    {
        var strategy = Strategy.StateMachineRuns(new CounterMachine(), maxSteps: 3);
        var run = strategy.Generate(MakeData());
        Assert.True(run.Steps.Count <= 3);
    }

    [Fact]
    public void StateMachine_WithMaxStepsZero_ProducesEmptyRun()
    {
        var strategy = Strategy.StateMachineRuns(new CounterMachine(), maxSteps: 0);
        var run = strategy.Generate(MakeData());
        Assert.Empty(run.Steps);
    }

    [Fact]
    public void StateMachine_ComposesWithGenerateCompose()
    {
        var derived = Strategy.Compose(ctx =>
            ctx.Generate(Strategy.StateMachineRuns(new CounterMachine(), maxSteps: 5)).Steps.Count);
        var count = derived.Generate(MakeData());
        Assert.True(count >= 0);
    }
}