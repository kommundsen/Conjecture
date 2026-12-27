// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Runtime.CompilerServices;
using System.Text;

namespace Conjecture.Internal;

/// <summary>Generates and runs one command sequence per example, and remembers the steps of the ones that failed.</summary>
internal sealed class AsyncStateMachineRunner<TState, TCommand>(
    IStateMachineAsync<TState, TCommand> machine,
    int maxSteps,
    CancellationToken cancellationToken)
{
    private readonly ConditionalWeakTable<Exception, IReadOnlyList<string>> stepsByFailure = [];

    internal async Task Run(ConjectureData data)
    {
        List<string> steps = [];
        int[]? starts = null;
        try
        {
            var state = await machine.InitialState(cancellationToken);
            var length = (int)data.NextInteger(0, (ulong)maxSteps);
            starts = data.StartCollection(length);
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
                var label = FormatterRegistry.Get<TCommand>()?.Format(command) ?? ValueDisplay.Format(command);
                steps.Add(label);
                state = await machine.RunCommand(state, command, cancellationToken);
                steps[^1] = $"{label} → state={ValueDisplay.Format(state)}";
                await machine.Invariant(state, cancellationToken);
            }
        }
        catch (Exception ex) when (ex is not UnsatisfiedAssumptionException && data.Status != Status.Overrun)
        {
            stepsByFailure.AddOrUpdate(ex, steps);
            throw;
        }
        finally
        {
            data.EndCollection(starts, steps.Count);
        }
    }

    internal string FormatFailure(TestRunResult result)
    {
        var steps = result.Failure is { } failure && stepsByFailure.TryGetValue(failure, out var failedSteps) ? failedSteps : [];
        StringBuilder message = new();
        message.AppendLine($"State machine failed after {result.ExampleCount} examples (shrunk {result.ShrinkCount} times)");
        message.AppendLine("Executed steps:");
        for (var i = 0; i < steps.Count; i++)
        {
            var marker = i == steps.Count - 1 ? " ✗" : "  ";
            message.AppendLine($"{marker}[{i}] {steps[i]}");
        }

        CounterexampleFormatter.AppendReproduceLine(message, result.Seed, hasAttribute: false);
        CounterexampleFormatter.AppendFailure(message, result);
        return message.ToString();
    }
}