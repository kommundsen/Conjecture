// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

namespace Conjecture.Internal;

internal abstract class TickRangeStrategy<T>(long minTicks, long maxTicks) : Strategy<T>
{
    internal sealed override T Generate(ConjectureData data)
    {
        var rangeMinus1 = unchecked((ulong)(maxTicks - minTicks));
        var edge = data.EdgeCaseRandom is { } random ? ChooseEdgeCase(random, minTicks, maxTicks) : null;
        var chosen = edge >= minTicks && edge <= maxTicks ? unchecked((ulong)(edge.Value - minTicks)) : (ulong?)null;
        var raw = data.NextInteger(0UL, rangeMinus1, chosen);
        return FromTicks(minTicks + (long)raw);
    }

    protected abstract T FromTicks(long ticks);

    /// <summary>Chooses a value to try more often, or <see langword="null"/>. Values outside of the limits are ignored.</summary>
    protected abstract long? ChooseEdgeCase(IRandom random, long min, long max);
}