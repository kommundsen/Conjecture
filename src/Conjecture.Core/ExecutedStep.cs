// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

namespace Conjecture;

/// <summary>One command that a state machine ran, with the state after it.</summary>
/// <typeparam name="TState">The type representing the system's state.</typeparam>
public readonly record struct ExecutedStep<TState>
{
    // Internal, and without a Deconstruct method, so that a step can get more properties later.
    internal ExecutedStep(TState state, string commandLabel)
    {
        State = state;
        CommandLabel = commandLabel;
    }

    /// <summary>The state after the command.</summary>
    public TState State { get; }

    /// <summary>What the command looks like in a failure message.</summary>
    public string CommandLabel { get; }
}
