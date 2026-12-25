// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Text;

namespace Conjecture.Core.Internal;

/// <summary>Generates and runs one command sequence per example, and remembers the last one that failed.</summary>
internal sealed class AsyncStateMachineRunner<TState, TCommand>(
    IStateMachineAsync<TState, TCommand> machine,
    int maxSteps,
    CancellationToken cancellationToken)
{
    private IReadOnlyList<string> lastFailedSteps = [];

    /// <summary>
    /// The last failure. Shrinking keeps every smaller example that fails, so it belongs to the smallest one.
    /// </summary>
    internal Exception? LastFailure { get; private set; }

    internal async Task Run(ConjectureData data)
    {
        List<string> steps = [];
        try
        {
            var state = await machine.InitialState(cancellationToken);
            var length = (int)data.NextInteger(0, (ulong)maxSteps);
            for (var i = 0; i < length; i++)
            {
                Strategy<TCommand>[] commands = [.. machine.Commands(state)];
                if (commands.Length == 0)
                {
                    break;
                }

                data.InsertCommandStart();
                var command = new OneOfStrategy<TCommand>(commands).Generate(data);
                var label = FormatterRegistry.Get<TCommand>()?.Format(command) ?? command?.ToString() ?? "null";
                steps.Add(label);
                state = await machine.RunCommand(state, command, cancellationToken);
                steps[^1] = $"{label} → state={state}";
                await machine.Invariant(state, cancellationToken);
            }
        }
        catch (Exception ex) when (ex is not UnsatisfiedAssumptionException && data.Status != Status.Overrun)
        {
            lastFailedSteps = steps;
            LastFailure = ex;
            throw;
        }
    }

    internal string FormatFailure(TestRunResult result)
    {
        StringBuilder message = new();
        message.AppendLine($"State machine failed after {result.ExampleCount} examples (shrunk {result.ShrinkCount} times)");
        message.AppendLine("Executed steps:");
        for (var i = 0; i < lastFailedSteps.Count; i++)
        {
            var marker = i == lastFailedSteps.Count - 1 ? " ✗" : "  ";
            message.AppendLine($"{marker}[{i}] {lastFailedSteps[i]}");
        }

        message.Append($"Reproduce with: new ConjectureSettings {{ Seed = 0x{result.Seed!.Value:X} }}");
        return message.ToString();
    }
}
