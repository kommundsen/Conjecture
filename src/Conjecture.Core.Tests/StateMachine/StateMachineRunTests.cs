// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Collections.Generic;

using Conjecture;

namespace Conjecture.Core.Tests.StateMachine;

public class StateMachineRunTests
{
    private static List<ExecutedStep<int>> TwoSteps() =>
    [
        new ExecutedStep<int>(10, "increment"),
        new ExecutedStep<int>(20, "increment"),
    ];

    [Fact]
    public void Steps_ReturnsStepsInOrder()
    {
        StateMachineRun<int> run = new(TwoSteps(), initialState: 0);
        Assert.Equal(2, run.Steps.Count);
    }

    [Fact]
    public void Steps_FirstElement_IsFirstSuppliedStep()
    {
        StateMachineRun<int> run = new(TwoSteps(), initialState: 0);
        Assert.Equal(10, run.Steps[0].State);
    }

    [Fact]
    public void FinalState_IsLastStepState_WhenStepsNonEmpty()
    {
        StateMachineRun<int> run = new(TwoSteps(), initialState: 0);
        Assert.Equal(20, run.FinalState);
    }

    [Fact]
    public void FinalState_IsInitialState_WhenNoSteps()
    {
        StateMachineRun<int> run = new([], initialState: 42);
        Assert.Equal(42, run.FinalState);
    }

    [Fact]
    public void ExecutedStep_HasState()
    {
        ExecutedStep<int> step = new(99, "cmd");
        Assert.Equal(99, step.State);
    }

    [Fact]
    public void ExecutedStep_HasCommandLabel()
    {
        ExecutedStep<int> step = new(0, "my-command");
        Assert.Equal("my-command", step.CommandLabel);
    }

    [Fact]
    public void ExecutedStep_IsValueEquatable()
    {
        ExecutedStep<int> a = new(5, "x");
        ExecutedStep<int> b = new(5, "x");
        Assert.Equal(a, b);
    }
}