// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using NUnit.Framework;

namespace Conjecture.NUnit.Tests.StateMachine;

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

[TestFixture]
public sealed class StateMachineReportingTests
{
    [Test]
    public void StatefulProperty_AfterStrategyInstantiation_FormatterIsRegisteredWithFormatterRegistry()
    {
        _ = new StateMachineStrategy<int, string>(new AlwaysFailReportingMachine(), maxSteps: 50);

        var formatter = FormatterRegistry.Get<StateMachineRun<int>>();
        Assert.That(formatter, Is.Not.Null);
    }

    [Test]
    public void StatefulProperty_FormatterOutput_ListsTheSteps()
    {
        _ = new StateMachineStrategy<int, string>(new AlwaysFailReportingMachine(), maxSteps: 50);

        List<ExecutedStep<int>> steps = [new ExecutedStep<int>(1, "cmd")];
        StateMachineRun<int> run = new(steps, 0);
        var formatter = FormatterRegistry.Get<StateMachineRun<int>>();
        Assert.That(formatter, Is.Not.Null);
        var formatted = formatter!.Format(run);
        Assert.That(formatted, Does.Contain("[0] cmd → state=1"));
    }
}