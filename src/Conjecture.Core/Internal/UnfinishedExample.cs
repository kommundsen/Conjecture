// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

namespace Conjecture.Internal;

/// <summary>An example that was running when its test process ended.</summary>
/// <param name="Nodes">Its values.</param>
/// <param name="HasValues">Whether all of its values were made, or those of a command. If not, <paramref name="Nodes"/> is empty.</param>
/// <param name="Seed">The seed of its run, or <see langword="null"/> if it came from a saved example or from shrinking.</param>
/// <param name="Commands">The commands of a state machine that ran, if it was in one.</param>
/// <param name="StoppedAfter">
/// How long it had run when the process was stopped, or <see langword="null"/> if the process crashed or was killed.
/// </param>
internal sealed record UnfinishedExample(
    IReadOnlyList<IRNode> Nodes, bool HasValues, ulong? Seed, IReadOnlyList<string> Commands, TimeSpan? StoppedAfter);