// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Collections.Generic;

using Conjecture;
using Conjecture.Internal;

namespace Conjecture.Core.Tests.Strategies;

public class IntegerStrategy_UInt128Tests
{
    [Fact]
    public void Integers_UInt128_DefaultRange_CoversValuesAboveULongMax()
    {
        // The old ulong-truncation bug restricts generated values to [0, ulong.MaxValue-1],
        // so values above ulong.MaxValue are never reachable. This test catches that regression.
        var strategy = Strategy.Integers<UInt128>();
        var samples = strategy.WithSeed(1UL).Sample(200);
        Assert.Contains(samples, v => v > (UInt128)ulong.MaxValue);
    }

    [Fact]
    public async Task Integers_UInt128_ShrinksTowardZero()
    {
        var strategy = Strategy.Integers<UInt128>(UInt128.MinValue, 1_000_000);
        ConjectureSettings settings = new() { MaxExamples = 200, Seed = 1UL, SaveExamples = false };

        var result = await TestRunner.Run(settings, data =>
        {
            _ = strategy.Generate(data);
            throw new Exception("always fails");
        });

        Assert.False(result.Passed);
        var replay = ConjectureData.ForRecord(result.Counterexample!);
        var shrunk = strategy.Generate(replay);
        Assert.Equal(UInt128.Zero, shrunk);
    }

    [Fact]
    public void For_UInt128_ResolvesAndProducesValuesAcrossFullRange()
    {
        var strategy = Strategy.For<UInt128>();
        var samples = strategy.WithSeed(7UL).Sample(200);
        Assert.All(samples, v => Assert.InRange(v, UInt128.MinValue, UInt128.MaxValue));
        Assert.Contains(samples, v => v > (UInt128)ulong.MaxValue);
    }
}