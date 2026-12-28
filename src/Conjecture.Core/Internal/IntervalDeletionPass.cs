// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

// Derived from the Python Hypothesis library.
// Original copyright: Copyright (c) 2013-present, David R. MacIver and contributors.

namespace Conjecture.Internal;

internal sealed class IntervalDeletionPass : IShrinkPass
{
    public string PassName => "interval_deletion";

    private static readonly int[] Sizes = [8, 4, 2];

    public async ValueTask<bool> TryReduce(ShrinkState state)
    {
        var progress = false;
        foreach (var size in Sizes)
        {
            for (var i = 0; i <= state.Nodes.Count - size;)
            {
                if (!ShrinkHelper.LeavesSameAsBefore(state.Nodes, i, size) && await state.TryUpdate(ShrinkHelper.WithoutInterval(state.Nodes, i, size)))
                {
                    progress = true;
                }
                else
                {
                    i++;
                }
            }
        }

        return progress;
    }
}