// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

// Derived from the Python Hypothesis library.
// Original copyright: Copyright (c) 2013-present, David R. MacIver and contributors.

namespace Conjecture.Internal;

/// <summary>Finds the smallest value for each number, by bisection.</summary>
internal sealed class IntegerReductionPass : IShrinkPass
{
    public string PassName => "integer_reduction";

    public async ValueTask<bool> TryReduce(ShrinkState state)
    {
        var progress = false;
        for (var i = 0; i < state.Nodes.Count; i++)
        {
            if (!state.Nodes[i].IsIntegerLike)
            {
                continue;
            }

            // Numbers count 0, -1, 1, -2, 2, ... so steps of 2 keep the sign.
            progress |= await ShrinkHelper.Lower(state, [i], 2);
            progress |= await ShrinkHelper.Lower(state, [i], 1);
        }

        return progress;
    }
}