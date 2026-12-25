// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

namespace Conjecture.Core.Tests.Strategies;

public class ScaledDecimalStrategyTests
{
    [Theory]
    [InlineData(-1000, 1000, 2)]
    [InlineData(0, 100, 0)]
    [InlineData(-5, -1, 6)]
    public void Decimals_WithScale_StaysInRangeAndScale(int min, int max, int scale)
    {
        var samples = Strategy.Decimals(min, max, scale).WithSeed(1UL).Sample(200);

        Assert.All(samples, value =>
        {
            Assert.InRange(value, min, max);
            Assert.Equal(decimal.Round(value, scale), value);
        });
        Assert.True(samples.Distinct().Count() > 1);
    }

    [Fact]
    public void Decimals_LimitsBetweenTwoSteps_StaysInsideTheLimits()
    {
        var samples = Strategy.Decimals(0.005m, 0.025m, 2).WithSeed(1UL).Sample(50);

        Assert.Equal([0.01m, 0.02m], samples.Distinct().Order());
    }

    [Fact]
    public void Decimals_MinEqualsMax_ReturnsThatValue()
    {
        var samples = Strategy.Decimals(42.5m, 42.5m, 1).WithSeed(1UL).Sample(20);

        Assert.All(samples, value => Assert.Equal(42.5m, value));
    }

    [Fact]
    public void Decimals_NoValueFits_Throws()
    {
        Assert.Throws<ArgumentException>(() => Strategy.Decimals(0.1m, 0.2m, 0));
    }

    [Theory]
    [InlineData(2, 1, 0)]
    [InlineData(0, 1, -1)]
    [InlineData(0, 1, 29)]
    [InlineData(0, 1000, 28)]
    public void Decimals_InvalidArguments_Throws(int min, int max, int scale)
    {
        Assert.ThrowsAny<ArgumentException>(() => Strategy.Decimals(min, max, scale));
    }

    [Fact]
    public void RoundingModes_GeneratesEveryMode()
    {
        var samples = Strategy.RoundingModes().WithSeed(1UL).Sample(200);

        Assert.Equal(Enum.GetValues<MidpointRounding>().Order(), samples.Distinct().Order());
    }
}
