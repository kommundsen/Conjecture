// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using Conjecture;
using Conjecture.Internal;

namespace Conjecture.Core.Tests.Strategies;

public class DateTimeOffsetStrategyTests
{
    private static ConjectureData MakeData(ulong seed = 42UL) =>
        ConjectureData.ForGeneration(new SplittableRandom(seed));

    [Fact]
    public void DateTimeOffsets_MinGreaterThanMax_Throws()
    {
        DateTimeOffset max = new(2030, 1, 1, 0, 0, 0, TimeSpan.Zero);
        DateTimeOffset min = new(2020, 1, 1, 0, 0, 0, TimeSpan.Zero);

        Assert.Throws<ArgumentOutOfRangeException>(() => Strategy.DateTimeOffsets(max, min));
    }

    [Fact]
    public void DateTimeOffsets_AlwaysReturnsUtcOffset()
    {
        var strategy = Strategy.DateTimeOffsets();
        var data = MakeData();

        for (var i = 0; i < 100; i++)
        {
            var value = strategy.Generate(data);
            Assert.Equal(TimeSpan.Zero, value.Offset);
        }
    }

    [Fact]
    public void DateTimeOffsets_BoundedWithNonUtcOffsets_ReturnsUtcOffset()
    {
        var offset = TimeSpan.FromHours(5);
        DateTimeOffset min = new(2000, 1, 1, 0, 0, 0, offset);
        DateTimeOffset max = new(2030, 12, 31, 23, 59, 59, offset);
        var strategy = Strategy.DateTimeOffsets(min, max);
        var data = MakeData();

        for (var i = 0; i < 100; i++)
        {
            var value = strategy.Generate(data);
            Assert.Equal(TimeSpan.Zero, value.Offset);
        }
    }
}