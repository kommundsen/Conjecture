// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using Conjecture.Internal;

namespace Conjecture;

internal sealed class DateTimeStrategy(DateTime min, DateTime max) : TickRangeStrategy<DateTime>(min.Ticks, max.Ticks)
{
    protected override DateTime FromTicks(long ticks)
    {
        return new(ticks, min.Kind);
    }

    protected override long ToTicks(DateTime value)
    {
        return value.Ticks;
    }

    protected override long? ChooseEdgeCase(IRandom random, long min, long max)
    {
        return TimeEdgeCases.Moment(random, min, max);
    }

    protected override IEnumerable<KeyValuePair<long, int>> GetConstants(CodeConstants constants)
    {
        return constants.Moments;
    }
}