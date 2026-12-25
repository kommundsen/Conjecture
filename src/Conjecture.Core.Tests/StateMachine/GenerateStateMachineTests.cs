// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Collections.Generic;

using Conjecture.Core;
using Conjecture.Core.Internal;

namespace Conjecture.Core.Tests.StateMachine;

public class GenerateStateMachineTests
{
    private sealed class CounterMachine : IStateMachine<int, string>
    {
        public int InitialState() => 0;
        public IEnumerable<Strategy<string>> Commands(int state) => [Strategy.Just("inc")];
        public int RunCommand(int state, string command) => state + 1;
        public void Invariant(int state) { }
    }

    private static ConjectureData MakeData(ulong seed = 42UL) =>
        ConjectureData.ForGeneration(new SplittableRandom(seed));

    [Fact]
    public void StateMachine_ReturnsStrategyOfStateMachineRun()
    {
        var strategy = Strategy.StateMachine<CounterMachine, int, string>();
        Assert.NotNull(strategy);
    }

    [Fact]
    public void StateMachine_DefaultMaxSteps_GeneratesRun()
    {
        var strategy = Strategy.StateMachine<CounterMachine, int, string>();
        var run = strategy.Generate(MakeData());
        Assert.NotNull(run);
    }

    [Fact]
    public void StateMachine_WithMaxStepsBound_StepsDoNotExceedBound()
    {
        var strategy = Strategy.StateMachine<CounterMachine, int, string>(maxSteps: 3);
        var run = strategy.Generate(MakeData());
        Assert.True(run.Steps.Count <= 3);
    }

    [Fact]
    public void StateMachine_WithMaxStepsZero_ProducesEmptyRun()
    {
        var strategy = Strategy.StateMachine<CounterMachine, int, string>(maxSteps: 0);
        var run = strategy.Generate(MakeData());
        Assert.Empty(run.Steps);
    }

    [Fact]
    public void StateMachine_ComposesWithGenerateCompose()
    {
        var derived = Strategy.Compose(ctx =>
            ctx.Generate(Strategy.StateMachine<CounterMachine, int, string>(maxSteps: 5)).Steps.Count);
        var count = derived.Generate(MakeData());
        Assert.True(count >= 0);
    }
}