// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

// Derived from the Python Hypothesis library.
// Original copyright: Copyright (c) 2013-present, David R. MacIver and contributors.

namespace Conjecture.Internal;

internal sealed class DeleteBlocksPass : IShrinkPass
{
    public string PassName => "delete_blocks";

    public async ValueTask<bool> TryReduce(ShrinkState state)
    {
        var progress = false;
        for (var i = 0; i < state.Nodes.Count;)
        {
            if (!ShrinkHelper.LeavesSameAsBefore(state.Nodes, i, 1) && await state.TryUpdate(ShrinkHelper.Without(state.Nodes, i)))
            {
                progress = true;
            }
            else
            {
                i++;
            }
        }

        return progress;
    }
}