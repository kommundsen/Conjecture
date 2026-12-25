// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

namespace Conjecture.Core;

/// <summary>
/// Defines a stateful system under test that needs <see langword="await"/>, such as a service or a database.
/// Run it with <c>Property.ForAll</c>. It has the same members as <see cref="IStateMachine{TState, TCommand}"/>.
/// </summary>
/// <typeparam name="TState">The type representing the system's state.</typeparam>
/// <typeparam name="TCommand">The type representing a command that can be applied to the state.</typeparam>
public interface IStateMachineAsync<TState, TCommand>
{
    /// <summary>
    /// Returns the initial state before any commands have been applied. Runs once per example,
    /// so reset the system under test here.
    /// </summary>
    /// <param name="cancellationToken">The token passed to <c>Property.ForAll</c>.</param>
    ValueTask<TState> InitialState(CancellationToken cancellationToken);

    /// <summary>
    /// Returns the commands that are applicable to the given <paramref name="state"/>.
    /// An empty enumerable signals that no further commands can be applied.
    /// </summary>
    /// <param name="state">The current state of the system.</param>
    IEnumerable<Strategy<TCommand>> Commands(TState state);

    /// <summary>
    /// Applies <paramref name="command"/> to the system and returns the resulting state.
    /// The original state must not be mutated; return a new state value instead.
    /// </summary>
    /// <param name="state">The current state of the system.</param>
    /// <param name="command">The command to apply.</param>
    /// <param name="cancellationToken">The token passed to <c>Property.ForAll</c>.</param>
    ValueTask<TState> RunCommand(TState state, TCommand command, CancellationToken cancellationToken);

    /// <summary>
    /// Asserts that <paramref name="state"/> satisfies all invariants of the system.
    /// Throw any exception to signal a violation; return normally to indicate the state is valid.
    /// </summary>
    /// <param name="state">The state to validate.</param>
    /// <param name="cancellationToken">The token passed to <c>Property.ForAll</c>.</param>
    ValueTask Invariant(TState state, CancellationToken cancellationToken);
}
