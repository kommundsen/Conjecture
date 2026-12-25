// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using Conjecture.Core;
using Conjecture.Time;

using Microsoft.Extensions.Time.Testing;

namespace Conjecture.Time.Tests;

public class TimeProviderStrategyTests
{
    [Theory]
    [InlineData(1)]
    [InlineData(5)]
    [InlineData(10)]
    public void ClockWithAdvances_AdvanceCountMatchesRequested(int advanceCount)
    {
        var strategy =
            Strategy.ClockWithAdvances(advanceCount, TimeSpan.FromSeconds(10));
        (_, var advances) = strategy.WithSeed(1UL).Sample();

        Assert.Equal(advanceCount, advances.Count);
    }

    [Fact]
    public void ClockWithAdvances_ForwardOnly_AllAdvancesAreNonNegative()
    {
        var strategy =
            Strategy.ClockWithAdvances(20, TimeSpan.FromMinutes(1), allowBackward: false);

        var samples =
            strategy.WithSeed(1UL).Sample(10);

        Assert.All(samples, static sample =>
            Assert.All(sample.Advances, static jump =>
                Assert.True(jump >= TimeSpan.Zero, $"Expected non-negative jump, got {jump}")));
    }

    [Fact]
    public void ClockWithAdvances_WithBackward_SomeAdvancesAreNegative()
    {
        var strategy =
            Strategy.ClockWithAdvances(10, TimeSpan.FromMinutes(1), allowBackward: true);

        var samples =
            strategy.WithSeed(42UL).Sample(30);

        var anyNegative = samples.Any(static s => s.Advances.Any(static j => j < TimeSpan.Zero));
        Assert.True(anyNegative, "Expected at least one negative advance across 30 samples with allowBackward: true");
    }

    [Fact]
    public void ClockWithAdvances_MaxJumpRespected()
    {
        var maxJump = TimeSpan.FromSeconds(30);
        var strategy =
            Strategy.ClockWithAdvances(10, maxJump, allowBackward: true);

        var samples =
            strategy.WithSeed(1UL).Sample(20);

        Assert.All(samples, sample =>
            Assert.All(sample.Advances, jump =>
                Assert.True(jump.Duration() <= maxJump, $"Jump {jump} exceeds maxJump {maxJump}")));
    }

    [Fact]
    public void AdvancingClocks_ProducesVariety()
    {
        var strategy = Strategy.AdvancingClocks(TimeSpan.FromMinutes(5));

        var samples = strategy.WithSeed(1UL).Sample(20);

        System.Collections.Generic.HashSet<DateTimeOffset> distinct = [.. samples.Select(static c => c.GetUtcNow())];
        Assert.True(distinct.Count >= 3, $"Expected at least 3 distinct UtcNow starting points, got {distinct.Count}");
    }
}