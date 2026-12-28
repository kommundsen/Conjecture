// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

// Derived from the Python Hypothesis library.
// Original copyright: Copyright (c) 2013-present, David R. MacIver and contributors.

using System.Collections.Generic;

using Conjecture.Internal;

namespace Conjecture;

internal sealed class StateMachineStrategy<TState, TCommand>(IStateMachine<TState, TCommand> machine, int maxSteps)
    : Strategy<StateMachineRun<TState>>, IStrategyProvider<StateMachineRun<TState>>
{
    static StateMachineStrategy()
    {
        FormatterRegistry.Register<StateMachineRun<TState>>(new StateMachineFormatter<TState>());
    }

    public Strategy<StateMachineRun<TState>> Create() => this;

    internal override StateMachineRun<TState> Generate(ConjectureData data)
    {
        var initialState = machine.InitialState();
        var state = initialState;
        var length = (int)data.NextInteger(0, (ulong)maxSteps);
        var formatter = FormatterRegistry.Get<TCommand>();
        List<ExecutedStep<TState>> steps = new(length);
        var starts = data.StartCollection(length);
        List<string>? stateTexts = data.IsForMessage ? [] : null;
        string? unfinished = null;

        try
        {
            for (var i = 0; i < length; i++)
            {
                Strategy<TCommand>[] commands = [.. machine.Commands(state)];
                if (commands.Length == 0)
                {
                    break;
                }

                data.InsertCommandStart();
                var command = new OneOfStrategy<TCommand>(commands).Generate(data);
                data.EndElement(starts, i);
                unfinished = formatter?.Format(command) ?? ValueDisplay.Format(command);
                data.NoteCommand(unfinished);
                state = machine.RunCommand(state, command);
                steps.Add(new(state, unfinished));
                unfinished = null;
                stateTexts?.Add(ValueDisplay.Format(state));
                machine.Invariant(state);
            }
        }
        catch (Exception ex) when (ex is not UnsatisfiedAssumptionException && data.Status != Status.Overrun)
        {
            FailedValue.Add(ex, () => StateMachineFormatter<TState>.FormatFailure(steps, stateTexts, unfinished));
            throw;
        }
        finally
        {
            data.EndCollection(starts, steps.Count + (unfinished is null ? 0 : 1));
        }

        return new(steps, initialState) { StateTexts = stateTexts };
    }
}