// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Numerics;

using Conjecture.Internal;

namespace Conjecture;

/// <summary>Counts in days, not ticks.</summary>
internal sealed class DateOnlyStrategy(DateOnly min, DateOnly max) : TickRangeStrategy<DateOnly>(min.DayNumber, max.DayNumber)
{
    protected override DateOnly FromTicks(long ticks)
    {
        return DateOnly.FromDayNumber((int)ticks);
    }

    protected override long ToTicks(DateOnly value)
    {
        return value.DayNumber;
    }

    protected override DrawnKind DrawnKind => DrawnKind.Day;

    protected override IReadOnlyList<BigInteger> Units { get; } = [1];

    protected override long? ChooseEdgeCase(IRandom random, long min, long max)
    {
        return TimeEdgeCases.Day(random, min * TimeSpan.TicksPerDay, max * TimeSpan.TicksPerDay) / TimeSpan.TicksPerDay;
    }

    protected override IEnumerable<KeyValuePair<long, int>> GetConstants(CodeConstants constants)
    {
        return constants.Moments.Select(c => KeyValuePair.Create(c.Key / TimeSpan.TicksPerDay, c.Value));
    }
}