// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using Conjecture.Internal;

namespace Conjecture;

internal sealed class TimeOnlyStrategy : TickRangeStrategy<TimeOnly>
{
    internal TimeOnlyStrategy(TimeOnly min, TimeOnly max) : base(min.Ticks, max.Ticks)
    {
    }

    protected override TimeOnly FromTicks(long ticks)
    {
        return new(ticks);
    }

    protected override long ToTicks(TimeOnly value)
    {
        return value.Ticks;
    }

    protected override long? ChooseEdgeCase(IRandom random, long min, long max)
    {
        return TimeEdgeCases.TimeOfDay(random, min, max);
    }

    protected override IEnumerable<KeyValuePair<long, int>> GetConstants(CodeConstants constants)
    {
        return constants.TimesOfDay;
    }
}