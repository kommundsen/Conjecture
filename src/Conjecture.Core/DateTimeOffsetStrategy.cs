// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using Conjecture.Internal;

namespace Conjecture;

internal sealed class DateTimeOffsetStrategy : TickRangeStrategy<DateTimeOffset>
{
    internal DateTimeOffsetStrategy(DateTimeOffset min, DateTimeOffset max) : base(min.UtcTicks, max.UtcTicks)
    {
    }

    protected override DateTimeOffset FromTicks(long ticks)
    {
        return new(ticks, TimeSpan.Zero);
    }

    protected override long ToTicks(DateTimeOffset value)
    {
        return value.UtcTicks;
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