// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using Conjecture.Internal;

namespace Conjecture.Core.Tests.Internal;

public sealed class StackGaugeTests
{
    private const long Megabyte = 1024 * 1024;

    [Fact]
    public void Note_ManyBytesForEachItem_LimitsTheItems()
    {
        var used = Megabyte;
        StackGauge gauge = new(_ => used);
        gauge.Start();

        used += 8 * Megabyte;

        Assert.True(gauge.Note(1_000));
        Assert.Equal(StackGauge.Comfortable / (8 * Megabyte) * 1_000, gauge.MostItems);
    }

    [Fact]
    public void Note_OtherInputNeedsLessForEachItem_KeepsTheLimit()
    {
        long used = 0;
        StackGauge gauge = new(_ => used);
        gauge.Start();
        used = 8 * Megabyte;
        gauge.Note(1_000);
        var most = gauge.MostItems;

        used = 9 * Megabyte;

        Assert.False(gauge.Note(100_000));
        Assert.Equal(most, gauge.MostItems);
    }

    [Theory]
    [InlineData(100_000L)]
    [InlineData(null)]
    public void Note_LittleOrUnknown_LimitsNothing(long? now)
    {
        StackGauge gauge = new(_ => now);
        gauge.Start();

        Assert.False(gauge.Note(12));
        Assert.Equal(int.MaxValue, gauge.MostItems);
    }
}