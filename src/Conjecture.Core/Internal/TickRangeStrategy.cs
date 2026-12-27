// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Numerics;

namespace Conjecture.Internal;

internal abstract class TickRangeStrategy<T>(long minTicks, long maxTicks) : Strategy<T>
    where T : notnull
{
    /// <summary>How to describe a limit between two values.</summary>
    protected virtual NumberKind Kind => NumberKind.Moment;

    protected virtual IReadOnlyList<BigInteger> Units => NumberLine.TimeUnits;

    internal sealed override T Generate(ConjectureData data)
    {
        return data.Experiment is { } experiment
            ? experiment.DrawNumber(data, NumberLine.Ticks(Kind, Units, ToTicks, FromTicks), FromTicks(minTicks), FromTicks(maxTicks), Draw)
            : Draw(data);
    }

    private T Draw(ConjectureData data)
    {
        var rangeMinus1 = unchecked((ulong)(maxTicks - minTicks));
        var edge = data.EdgeCaseRandom is { } random ? ChooseEdgeCase(random, minTicks, maxTicks) : null;
        var chosen = edge >= minTicks && edge <= maxTicks ? unchecked((ulong)(edge.Value - minTicks)) : (ulong?)null;
        var raw = data.NextInteger(0UL, rangeMinus1, chosen);
        return FromTicks(minTicks + (long)raw);
    }

    protected abstract T FromTicks(long ticks);

    protected abstract long ToTicks(T value);

    /// <summary>Chooses a value to try more often, or <see langword="null"/>. Values outside of the limits are ignored.</summary>
    protected abstract long? ChooseEdgeCase(IRandom random, long min, long max);
}