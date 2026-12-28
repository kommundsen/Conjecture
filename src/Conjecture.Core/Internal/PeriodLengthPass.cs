// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

namespace Conjecture.Internal;

/// <summary>
/// Makes a period shorter and moves a later one along with its end, for bugs that need one to start where the other ends.
/// The length and the start have other limits, and the length can count something longer than the start does, such as minutes.
/// </summary>
internal sealed class PeriodLengthPass : IShrinkPass
{
    // With many numbers, most pairs have nothing to do with each other.
    private const int MaxPartners = 4;

    // Numbers count 0, -1, 1, -2, 2, ... when they have two sides, so 2 moves one of those by 1.
    private static readonly ulong[] Units = [1, 2];
    private static readonly ulong[] TimeUnits =
        [1, 2, TimeSpan.TicksPerSecond, TimeSpan.TicksPerMinute, TimeSpan.TicksPerHour, TimeSpan.TicksPerDay];

    public string PassName => "period_length";

    public async ValueTask<bool> TryReduce(ShrinkState state)
    {
        var progress = false;
        for (var i = 0; i < state.Nodes.Count; i++)
        {
            // Without this, thousands of zeros are compared with each other.
            if (state.Nodes[i].Kind != IRNodeKind.Integer || state.Nodes[i].Value <= state.Nodes[i].Min)
            {
                continue;
            }

            var partners = 0;
            for (var j = i + 1; j < state.Nodes.Count && partners < MaxPartners; j++)
            {
                if (!CanBePeriod(state.Nodes[i], state.Nodes[j]))
                {
                    continue;
                }

                partners++;
                (var length, var start) = state.Nodes[i].Max < state.Nodes[j].Max ? (i, j) : (j, i);
                foreach (var unit in state.Nodes[start].Max >= TimeSpan.TicksPerDay ? TimeUnits : Units)
                {
                    progress |= await TryShorten(state, length, start, unit);
                }

                if (i >= state.Nodes.Count)
                {
                    return progress;
                }
            }
        }

        return progress;
    }

    private static bool CanBePeriod(IRNode node, IRNode other)
    {
        // Other passes lower two numbers with the same limits.
        return node.Kind == IRNodeKind.Integer && other.Kind == IRNodeKind.Integer && node.Max != other.Max
            && node.Value > node.Min && other.Value > other.Min;
    }

    private static async ValueTask<bool> TryShorten(ShrinkState state, int lengthIndex, int startIndex, ulong unit)
    {
        // A smaller example can have other nodes here.
        if (Math.Max(lengthIndex, startIndex) >= state.Nodes.Count || !CanBePeriod(state.Nodes[lengthIndex], state.Nodes[startIndex]))
        {
            return false;
        }

        var length = state.Nodes[lengthIndex];
        var start = state.Nodes[startIndex];
        var most = Math.Min(length.Value - length.Min, (start.Value - start.Min) / unit);
        return await ShrinkHelper.Lower(length.Value, length.Value - most, 1, value =>
        {
            if (Math.Max(lengthIndex, startIndex) >= state.Nodes.Count)
            {
                return ValueTask.FromResult(false);
            }

            var candidate = ShrinkHelper.Replace(state.Nodes, lengthIndex, length.WithValue(value));
            candidate[startIndex] = start.WithValue(start.Value - ((length.Value - value) * unit));
            return state.TryUpdate(candidate);
        });
    }
}