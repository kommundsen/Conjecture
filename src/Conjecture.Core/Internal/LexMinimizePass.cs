// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

// Derived from the Python Hypothesis library.
// Original copyright: Copyright (c) 2013-present, David R. MacIver and contributors.

namespace Conjecture.Internal;

internal sealed class LexMinimizePass : IShrinkPass
{
    public string PassName => "lex_minimize";

    public async ValueTask<bool> TryReduce(ShrinkState state)
    {
        var progress = false;
        for (var i = 0; i < state.Nodes.Count; i++)
        {
            var node = state.Nodes[i];
            if (!node.IsIntegerLike)
            {
                continue;
            }

            if (node.Value == node.Min)
            {
                continue;
            }

            // Try decrementing by 1; if rejected, try larger steps toward min.
            // The step becomes 0 when it doubles past 64 bits.
            for (ulong step = 1; step != 0 && step <= node.Value - node.Min; step *= 2)
            {
                var candidate = ShrinkHelper.Replace(state.Nodes, i,
                    node.WithValue(node.Value - step));
                if (await state.TryUpdate(candidate))
                {
                    progress = true;
                    break;
                }
            }
        }
        return progress;
    }
}