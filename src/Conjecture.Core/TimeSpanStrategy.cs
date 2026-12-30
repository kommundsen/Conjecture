// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using Conjecture.Internal;

namespace Conjecture;

internal sealed class TimeSpanStrategy : TickRangeStrategy<TimeSpan>
{
    internal TimeSpanStrategy(TimeSpan min, TimeSpan max) : base(min.Ticks, max.Ticks)
    {
    }

    protected override TimeSpan FromTicks(long ticks)
    {
        return TimeSpan.FromTicks(ticks);
    }

    protected override long ToTicks(TimeSpan value)
    {
        return value.Ticks;
    }

    protected override NumberKind Kind => NumberKind.Fraction;

    protected override DrawnKind DrawnKind => DrawnKind.Duration;

    protected override long? ChooseEdgeCase(IRandom random, long min, long max)
    {
        return TimeEdgeCases.Duration(random, min, max);
    }

    protected override IEnumerable<KeyValuePair<long, int>> GetConstants(CodeConstants constants)
    {
        return constants.Durations;
    }
}