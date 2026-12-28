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
    private IReadOnlyList<string> lastSteps = [];

    internal async Task Run(ConjectureData data)
    {
        List<string> steps = [];
        lastSteps = steps;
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
                data.NoteCommand(label);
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

    /// <summary>Lists the steps of the example that ran last. The last step can lack its state, because the command didn't finish.</summary>
    internal string DescribeLastExample(ulong? seed)
    {
        StringBuilder message = new();
        AppendSteps(message, [.. lastSteps], failedStep: null);
        CounterexampleFormatter.AppendReproduceLine(message, seed, hasAttribute: false);
        return message.ToString();
    }

    internal string FormatFailure(TestRunResult result)
    {
        var steps = result.Failure is { } failure && stepsByFailure.TryGetValue(failure, out var failedSteps) ? failedSteps : [];
        StringBuilder message = new();
        message.AppendLine($"State machine failed after {Amount.Of(result.ExampleCount, "example")} (shrunk {Amount.Of(result.ShrinkCount, "time")})");
        AppendSteps(message, steps, steps.Count - 1);
        CounterexampleFormatter.AppendReproduceLine(message, result.Seed, hasAttribute: false);
        CounterexampleFormatter.AppendShrinkingStopped(message, result);
        return message.ToString();
    }

    private static void AppendSteps(StringBuilder message, IReadOnlyList<string> steps, int? failedStep)
    {
        message.AppendLine("Executed steps:");
        for (var i = 0; i < steps.Count; i++)
        {
            message.AppendLine($"{(i == failedStep ? " ✗" : "  ")}[{i}] {steps[i]}");
        }
    }
}