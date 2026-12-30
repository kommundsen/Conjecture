// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

namespace Conjecture.Internal;

/// <summary>
/// Lowers a number that decides how many values are drawn after it, and removes the values that are too many. With only the number
/// lowered, everything after them would get the value of something else.
/// </summary>
internal sealed class LowerCountPass : IShrinkPass
{
    // What needs its own value is mostly drawn right at the end.
    private const int MaxKept = 32;

    private const int MaxLessAtEnd = 3;

    public string PassName => "lower_count";

    public async ValueTask<bool> TryReduce(ShrinkState state)
    {
        var progress = false;
        var failures = 0;
        for (var i = 0; i < state.Nodes.Count;)
        {
            if (state.Nodes.Count > ShrinkHelper.Large && failures == ShrinkHelper.MostFailuresInLarge)
            {
                break;
            }

            var node = state.Nodes[i];
            if (node.Kind != IRNodeKind.Integer || node.Value <= node.Min || state.Collections.Any(collection => collection.SizeNode == i))
            {
                i++;
            }
            else if (await TryLower(state, i))
            {
                progress = true;
                failures = 0;
            }
            else
            {
                i++;
                failures++;
            }
        }

        return progress;
    }

    private async ValueTask<bool> TryLower(ShrinkState state, int index)
    {
        var nodes = state.Nodes;
        var number = nodes[index];
        for (var by = number.Value - number.Min; by > 0; by /= 2)
        {
            var lowered = ShrinkHelper.Replace(nodes, index, number.WithValue(number.Value - by));
            var used = await state.FindUsedNodes(lowered, PassName);
            if (used is null)
            {
                return !ReferenceEquals(state.Nodes, nodes);
            }

            if (used.Count >= nodes.Count)
            {
                // Most numbers decide nothing, and this costs one call for each of them.
                return false;
            }

            // With other values, the end can draw fewer of them too. Then the run used less than the smaller number explains.
            var tooMany = nodes.Count - used.Count;
            for (var removed = tooMany; removed > Math.Max(0, tooMany - MaxLessAtEnd); removed--)
            {
                var most = Math.Min(MaxKept, nodes.Count - removed - index - 1);
                for (var kept = 1; kept <= most && (kept > used.Count || used[^kept].Kind == nodes[^kept].Kind); kept++)
                {
                    if (await state.TryUpdate([.. lowered.Take(nodes.Count - removed - kept), .. nodes.Skip(nodes.Count - kept)]))
                    {
                        return true;
                    }
                }
            }
        }

        return false;
    }
}