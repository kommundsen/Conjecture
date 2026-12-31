// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using Conjecture.Internal;

namespace Conjecture;

internal sealed class WeightedStrategy<T> : Strategy<T>
{
    private readonly Strategy<T>[] strategies;
    private readonly ulong[] ends;

    internal WeightedStrategy(ReadOnlySpan<(int Weight, Strategy<T> Strategy)> choices)
    {
        strategies = new Strategy<T>[choices.Length];
        ends = new ulong[choices.Length];
        var end = 0UL;
        for (var i = 0; i < choices.Length; i++)
        {
            end += (ulong)choices[i].Weight;
            ends[i] = end;
            strategies[i] = choices[i].Strategy;
        }
    }

    internal override T Generate(ConjectureData data)
    {
        var start = data.StartValue();

        // The node is the index and not a number below the sum, so that it shrinks as fast as without weights.
        var index = data.NextInteger(0, (ulong)(strategies.Length - 1), Choose(data.Random));
        var value = strategies[(int)index].Generate(data);
        data.EndValue(start, typeof(WeightedStrategy<T>));
        return value;
    }

    private ulong? Choose(IRandom? random)
    {
        if (random is null)
        {
            return null;
        }

        var number = PrngAdapter.NextUInt64(random, ends[^1] - 1);
        var index = 0;
        while (number >= ends[index])
        {
            index++;
        }

        return (ulong)index;
    }
}