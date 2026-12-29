// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

namespace Conjecture.Internal;

/// <summary>
/// Counts the nodes that one pass couldn't lower, by their value. A large text has thousands of the same character, and when many of
/// them have to stay, the others most likely do too.
/// </summary>
internal sealed class StuckNodes
{
    private readonly Dictionary<(IRNodeKind Kind, ulong Value, ulong Min), int> failures = [];

    /// <summary>Whether enough nodes like this one were tried. Never in a small example, which has time for all of them.</summary>
    internal bool IsStuck(ShrinkState state, IRNode node)
    {
        return state.Nodes.Count > ShrinkHelper.Large && failures.GetValueOrDefault(KeyOf(node)) >= ShrinkHelper.MostFailuresInLarge;
    }

    internal void Note(IRNode node, bool isLowered)
    {
        failures[KeyOf(node)] = isLowered ? 0 : failures.GetValueOrDefault(KeyOf(node)) + 1;
    }

    private static (IRNodeKind Kind, ulong Value, ulong Min) KeyOf(IRNode node)
    {
        return (node.Kind, node.Value, node.Min);
    }
}
