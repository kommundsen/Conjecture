// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

namespace Conjecture.Core.Tests.StateMachine;

public class StateMachineFormatterTests
{
    private static List<ExecutedStep<int>> Steps(params string[] labels)
    {
        return [.. labels.Select(static (label, i) => new ExecutedStep<int>(i + 1, label))];
    }

    private static string Lines(params string[] lines)
    {
        return string.Join(Environment.NewLine, lines);
    }

    [Fact]
    public void Format_PassedRun_ListsTheStepsWithTheirStates()
    {
        StateMachineRun<int> run = new(Steps("Push(1)", "Push(2)"), 0, failureStepIndex: null);

        Assert.Equal(
            Lines("2 steps", "  [0] Push(1) → state=1", "  [1] Push(2) → state=2"),
            new StateMachineFormatter<int>().Format(run));
    }

    [Fact]
    public void Format_NoSteps_SaysSo()
    {
        StateMachineRun<int> run = new([], 0, failureStepIndex: null);

        Assert.Equal("no steps", new StateMachineFormatter<int>().Format(run));
    }

    [Fact]
    public void FormatFailure_InvariantFailed_MarksTheLastStep()
    {
        Assert.Equal(
            Lines("2 steps", "  [0] Push(1) → state=1", " ✗[1] Push(2) → state=2"),
            StateMachineFormatter<int>.FormatFailure(Steps("Push(1)", "Push(2)"), stateTexts: null, unfinished: null));
    }

    [Fact]
    public void FormatFailure_CommandFailed_MarksItWithoutAState()
    {
        Assert.Equal(
            Lines("2 steps", "  [0] Push(1) → state=1", " ✗[1] Pop"),
            StateMachineFormatter<int>.FormatFailure(Steps("Push(1)"), stateTexts: null, unfinished: "Pop"));
    }
}
