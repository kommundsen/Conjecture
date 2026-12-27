// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

// Derived from the Python Hypothesis library.
// Original copyright: Copyright (c) 2013-present, David R. MacIver and contributors.

using System.Collections.Generic;

namespace Conjecture;

/// <summary>
/// Represents the result of a single stateful test run, containing the sequence of executed
/// steps, the final state, and information about any invariant violation that occurred.
/// </summary>
/// <typeparam name="TState">The type representing the system's state.</typeparam>
public sealed class StateMachineRun<TState>
{
    private readonly TState initialState;

    internal StateMachineRun(IReadOnlyList<ExecutedStep<TState>> steps, TState initialState, int? failureStepIndex)
    {
        Steps = steps;
        this.initialState = initialState;
        FailureStepIndex = failureStepIndex;
    }

    /// <summary>Gets the sequence of executed steps in the order they were applied.</summary>
    public IReadOnlyList<ExecutedStep<TState>> Steps { get; }

    /// <summary>What the state looked like after each step, or <see langword="null"/> if nobody noted it. A command may change the state object of an earlier step.</summary>
    internal IReadOnlyList<string>? StateTexts { get; init; }

    /// <summary>
    /// Gets the 0-based index of the step at which an invariant violation was detected,
    /// or <see langword="null"/> if the run completed without a violation.
    /// </summary>
    public int? FailureStepIndex { get; }

    /// <summary>
    /// Gets the state after the last executed step, or the initial state when no steps were executed.
    /// </summary>
    public TState FinalState => Steps.Count > 0 ? Steps[^1].State : initialState;

    /// <summary>
    /// Gets a value indicating whether the run completed without an invariant violation.
    /// </summary>
    public bool Passed => FailureStepIndex is null;
}