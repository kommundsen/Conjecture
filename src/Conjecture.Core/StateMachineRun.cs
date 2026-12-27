// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

// Derived from the Python Hypothesis library.
// Original copyright: Copyright (c) 2013-present, David R. MacIver and contributors.

using System.Collections.Generic;

namespace Conjecture;

/// <summary>
/// A run of a state machine in which every step and the invariant passed. A run that fails ends the example before the test gets it.
/// </summary>
/// <typeparam name="TState">The type representing the system's state.</typeparam>
public sealed class StateMachineRun<TState>
{
    private readonly TState initialState;

    internal StateMachineRun(IReadOnlyList<ExecutedStep<TState>> steps, TState initialState)
    {
        Steps = steps;
        this.initialState = initialState;
    }

    /// <summary>Gets the sequence of executed steps in the order they were applied.</summary>
    public IReadOnlyList<ExecutedStep<TState>> Steps { get; }

    /// <summary>What the state looked like after each step, or <see langword="null"/> if nobody noted it. A command may change the state object of an earlier step.</summary>
    internal IReadOnlyList<string>? StateTexts { get; init; }

    /// <summary>
    /// Gets the state after the last executed step, or the initial state when no steps were executed.
    /// </summary>
    public TState FinalState => Steps.Count > 0 ? Steps[^1].State : initialState;
}