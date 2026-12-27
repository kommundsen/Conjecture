// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using Conjecture;
using Conjecture.Internal;

using Xunit;

namespace Conjecture.Xunit.V3.Tests.StateMachine;

internal sealed class AlwaysFailReportingMachine : IStateMachine<int, string>
{
    public int InitialState() => 0;
    public IEnumerable<Strategy<string>> Commands(int state) => [Strategy.Constant("cmd")];
    public int RunCommand(int state, string command) => state + 1;
    public void Invariant(int state) => throw new InvalidOperationException("always fails");
}

internal sealed class FailsAtThreeReportingMachine : IStateMachine<int, string>
{
    public int InitialState() => 0;
    public IEnumerable<Strategy<string>> Commands(int state) => [Strategy.Constant("step")];
    public int RunCommand(int state, string _) => state + 1;
    public void Invariant(int state)
    {
        if (state >= 3)
        {
            throw new InvalidOperationException($"state {state} exceeded");
        }
    }
}

public class StateMachineReportingTests
{
    [Fact]
    public void StatefulProperty_AfterStrategyInstantiation_FormatterIsRegisteredWithFormatterRegistry()
    {
        _ = new StateMachineStrategy<int, string>(new AlwaysFailReportingMachine(), maxSteps: 50);

        var formatter = FormatterRegistry.Get<StateMachineRun<int>>();
        Assert.NotNull(formatter);
    }

    [Fact]
    public void StatefulProperty_FormatterOutput_ContainsStepSequenceAndFailsHereAnnotation()
    {
        _ = new StateMachineStrategy<int, string>(new AlwaysFailReportingMachine(), maxSteps: 50);

        List<ExecutedStep<int>> steps = [new ExecutedStep<int>(1, "cmd")];
        StateMachineRun<int> run = new(steps, 0, 0);
        var formatter = FormatterRegistry.Get<StateMachineRun<int>>();
        Assert.NotNull(formatter);
        var formatted = formatter!.Format(run);
        Assert.Contains("state = InitialState();", formatted);
        Assert.Contains("// \u2190 fails here", formatted);
    }

    [Fact]
    public async Task StatefulProperty_FailureMessage_ContainsSeedReproductionLine()
    {
        var result = await TestRunner.Run(
            new ConjectureSettings { MaxExamples = 1, Seed = 0xCAFEUL, SaveExamples = false },
            data => _ = Strategy.StateMachineRuns(new AlwaysFailReportingMachine(), maxSteps: 3).Generate(data));

        Assert.False(result.Passed);
        var message = TestCaseHelper.BuildFailureMessage(result, []);
        Assert.Contains("Reproduce with: [PropertyTest(Seed = 0xCAFE)]", message);
    }

    [Fact]
    public async Task StatefulProperty_ShrinkCount_IsReportedInResult()
    {
        var result = await TestRunner.Run(
            new ConjectureSettings { MaxExamples = 50, Seed = 1UL, SaveExamples = false },
            data => _ = Strategy.StateMachineRuns(new FailsAtThreeReportingMachine(), maxSteps: 20).Generate(data));

        Assert.False(result.Passed);
        Assert.True(result.ShrinkCount > 0, $"Expected shrink count > 0, got {result.ShrinkCount}.");
    }
}