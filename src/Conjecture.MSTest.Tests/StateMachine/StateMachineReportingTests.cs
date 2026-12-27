// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using Conjecture;
using Conjecture.Internal;

using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Conjecture.MSTest.Tests.StateMachine;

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
    public void StatefulProperty_FormatterOutput_ContainsStepSequenceAndFailsHereAnnotation()
    {
        _ = new StateMachineStrategy<int, string>(new AlwaysFailReportingMachine(), maxSteps: 50);

        List<ExecutedStep<int>> steps = [new ExecutedStep<int>(1, "cmd")];
        StateMachineRun<int> run = new(steps, 0, 0);
        var formatter = FormatterRegistry.Get<StateMachineRun<int>>();
        Assert.IsNotNull(formatter);
        var formatted = formatter!.Format(run);
        Assert.IsTrue(formatted.Contains("state = InitialState();"), $"Expected step sequence in: {formatted}");
        Assert.IsTrue(formatted.Contains("// \u2190 fails here"), $"Expected failure annotation in: {formatted}");
    }

    [TestMethod]
    public async Task StatefulProperty_FailureMessage_ContainsSeedReproductionLine()
    {
        var result = await TestRunner.Run(
            new ConjectureSettings { MaxExamples = 1, Seed = 0xCAFEUL, SaveExamples = false },
            data => _ = Strategy.StateMachineRuns(new AlwaysFailReportingMachine(), maxSteps: 3).Generate(data));

        Assert.IsFalse(result.Passed);
        var message = TestCaseHelper.BuildFailureMessage(result, []);
        Assert.IsTrue(
            message.Contains("Reproduce with: [PropertyTest(Seed = 0xCAFE)]"),
            $"Expected seed reproduction line in: {message}");
    }

    [TestMethod]
    public async Task StatefulProperty_ShrinkCount_IsReportedInResult()
    {
        var result = await TestRunner.Run(
            new ConjectureSettings { MaxExamples = 50, Seed = 1UL, SaveExamples = false },
            data => _ = Strategy.StateMachineRuns(new FailsAtThreeReportingMachine(), maxSteps: 20).Generate(data));

        Assert.IsFalse(result.Passed);
        Assert.IsTrue(result.ShrinkCount > 0, $"Expected shrink count > 0, got {result.ShrinkCount}.");
    }
}