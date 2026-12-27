// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Numerics;

namespace Conjecture.Internal;

internal abstract class TickRangeStrategy<T>(long minTicks, long maxTicks) : Strategy<T>
    where T : notnull
{
    private readonly ZeroFirst<long> numbers = new(minTicks, maxTicks);
    private Func<long, ulong?>? toNumber;

    /// <summary>How to describe a limit between two values.</summary>
    protected virtual NumberKind Kind => NumberKind.Moment;

    protected virtual DrawnKind DrawnKind => DrawnKind.Moment;

    protected virtual IReadOnlyList<BigInteger> Units => NumberLine.TimeUnits;

    internal sealed override (T Min, T Max)? Limits => (FromTicks(minTicks), FromTicks(maxTicks));

    internal sealed override T Generate(ConjectureData data)
    {
        return data.Experiment is { } experiment
            ? experiment.DrawNumber(data, NumberLine.Ticks(Kind, Units, ToTicks, FromTicks), FromTicks(minTicks), FromTicks(maxTicks), Draw)
            : Draw(data);
    }

    private T Draw(ConjectureData data)
    {
        var last = (ulong)numbers.Last;
        var chosen = data.TryChooseConstant(this, static (strategy, constants) => strategy.FindConstants(constants), out var constant)
            ? ToNumber(constant)
            : EdgeCases.NearEarlier(data, last, numbers.HasBothSides, Units, toNumber ??= ticks => ToNumber(ticks))
                ?? (data.EdgeCaseRandom is { } random ? ToNumber(ChooseEdgeCase(random, minTicks, maxTicks)) : null);
        var ticks = numbers.FromNumber(data.NextInteger(0UL, last, chosen));
        data.NoteNumber(DrawnKind, ticks);
        return FromTicks(ticks);
    }

    private ulong? ToNumber(long? ticks)
    {
        return ticks >= minTicks && ticks <= maxTicks ? (ulong)numbers.ToNumber(ticks.Value) : null;
    }

    /// <summary>The values in the code and the ones next to them.</summary>
    private IEnumerable<Constant<long>> FindConstants(CodeConstants constants)
    {
        return
            from constant in GetConstants(constants)
            from near in new[] { constant.Key - 1, constant.Key, constant.Key + 1 }
            where near >= minTicks && near <= maxTicks
            select new Constant<long>(near, (ulong)near, constant.Value);
    }

    /// <summary>The constants of this type, in the same unit as the limits.</summary>
    protected abstract IEnumerable<KeyValuePair<long, int>> GetConstants(CodeConstants constants);

    protected abstract T FromTicks(long ticks);

    protected abstract long ToTicks(T value);

    /// <summary>Chooses a value to try more often, or <see langword="null"/>. Values outside of the limits are ignored.</summary>
    protected abstract long? ChooseEdgeCase(IRandom random, long min, long max);
}