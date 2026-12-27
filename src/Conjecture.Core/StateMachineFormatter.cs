// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

// Derived from the Python Hypothesis library.
// Original copyright: Copyright (c) 2013-present, David R. MacIver and contributors.

using System.Text;

using Conjecture.Internal;

namespace Conjecture;

/// <summary>Formats a <see cref="StateMachineRun{TState}"/> as a list of its steps, with the state after each one.</summary>
/// <typeparam name="TState">The type representing the system's state.</typeparam>
internal sealed class StateMachineFormatter<TState> : IValueFormatter<StateMachineRun<TState>>
{
    /// <inheritdoc/>
    public string Format(StateMachineRun<TState> value)
    {
        return Format(value.Steps, value.StateTexts, unfinished: null, value.FailureStepIndex);
    }

    /// <summary>Formats a run that ended with an exception.</summary>
    /// <param name="steps">The commands that returned a state.</param>
    /// <param name="stateTexts">What the states looked like, or <see langword="null"/> to format them now.</param>
    /// <param name="unfinished">The command that threw, or <see langword="null"/> if the invariant failed after the last step.</param>
    internal static string FormatFailure(IReadOnlyList<ExecutedStep<TState>> steps, IReadOnlyList<string>? stateTexts, string? unfinished)
    {
        return Format(steps, stateTexts, unfinished, unfinished is null ? steps.Count - 1 : steps.Count);
    }

    private static string Format(IReadOnlyList<ExecutedStep<TState>> steps, IReadOnlyList<string>? stateTexts, string? unfinished, int? failedStep)
    {
        List<string> lines = [.. steps.Select((step, i) => $"{step.CommandLabel} → state={stateTexts?[i] ?? ValueDisplay.Format(step.State)}")];
        if (unfinished is not null)
        {
            lines.Add(unfinished);
        }

        if (lines.Count == 0)
        {
            return "no steps";
        }

        StringBuilder text = new(lines.Count == 1 ? "1 step" : $"{lines.Count} steps");
        for (var i = 0; i < lines.Count; i++)
        {
            text.AppendLine().Append($"{(i == failedStep ? " ✗" : "  ")}[{i}] {lines[i]}");
        }

        return text.ToString();
    }
}
