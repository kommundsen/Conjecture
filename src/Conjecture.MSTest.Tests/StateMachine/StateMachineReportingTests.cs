// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

namespace Conjecture.MSTest.Tests.StateMachine;

internal sealed class AlwaysFailReportingMachine : IStateMachine<int, string>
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

internal sealed class FailsAtThreeReportingMachine : IStateMachine<int, string>
{
    public int InitialState()
    {
        return 0;
    }

    public IEnumerable<Strategy<string>> Commands(int state)
    {
        return [Strategy.Constant("step")];
    }

    public int RunCommand(int state, string _)
    {
        return state + 1;
    }

    public void Invariant(int state)
    {
        if (state >= 3)
        {
            throw new InvalidOperationException($"state {state} exceeded");
        }
    }
}

[TestClass]
public sealed class StateMachineReportingTests
{
    [TestMethod]
    public void StatefulProperty_AfterStrategyInstantiation_FormatterIsRegisteredWithFormatterRegistry()
    {
        _ = new StateMachineStrategy<int, string>(new AlwaysFailReportingMachine(), maxSteps: 50);

        var formatter = FormatterRegistry.Get<StateMachineRun<int>>();
        Assert.IsNotNull(formatter);
    }

    [TestMethod]
    public void StatefulProperty_FormatterOutput_ListsTheSteps()
    {
        _ = new StateMachineStrategy<int, string>(new AlwaysFailReportingMachine(), maxSteps: 50);

        List<ExecutedStep<int>> steps = [new ExecutedStep<int>(1, "cmd")];
        StateMachineRun<int> run = new(steps, 0);
        var formatter = FormatterRegistry.Get<StateMachineRun<int>>();
        Assert.IsNotNull(formatter);
        var formatted = formatter!.Format(run);
        Assert.IsTrue(formatted.Contains("[0] cmd → state=1"), $"Expected the failed step in: {formatted}");
    }
}