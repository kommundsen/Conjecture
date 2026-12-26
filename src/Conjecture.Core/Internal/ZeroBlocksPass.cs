// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

// Derived from the Python Hypothesis library.
// Original copyright: Copyright (c) 2013-present, David R. MacIver and contributors.

namespace Conjecture.Internal;

/// <summary>Sets values to their minimum: all at once first, then half as many at a time down to single ones.</summary>
internal sealed class ZeroBlocksPass : IShrinkPass
{
    public string PassName => "zero_blocks";

    public async ValueTask<bool> TryReduce(ShrinkState state)
    {
        var progress = false;
        for (var size = state.Nodes.Count; size > 0; size /= 2)
        {
            // Right-to-left: the first nodes, such as the size of a list, decide what the later ones are for.
            for (var end = state.Nodes.Count; end > 0; end = Math.Min(end - size, state.Nodes.Count))
            {
                IRNode[] candidate = [.. state.Nodes];
                for (var i = Math.Max(0, end - size); i < end; i++)
                {
                    if (candidate[i].IsIntegerLike || candidate[i].Kind == IRNodeKind.Boolean)
                    {
                        candidate[i] = candidate[i].WithValue(candidate[i].Min);
                    }
                }

                progress |= await state.TryUpdate(candidate);
            }
        }

        return progress;
    }
}