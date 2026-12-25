// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using Conjecture;

using Microsoft.Extensions.Time.Testing;

namespace Conjecture.Core.Tests.Strategies;

public class ClockStrategyTests
{
    [Theory]
    [InlineData(1)]
    [InlineData(5)]
    [InlineData(10)]
    public void ClocksWithAdvances_AdvanceCountMatchesRequested(int advanceCount)
    {
        var strategy =
            Strategy.ClocksWithAdvances(advanceCount, TimeSpan.FromSeconds(10), CreateClock);
        (_, var advances) = strategy.WithSeed(1UL).Sample();

        Assert.Equal(advanceCount, advances.Count);
    }

    [Fact]
    public void ClocksWithAdvances_ForwardOnly_AllAdvancesAreNonNegative()
    {
        var strategy =
            Strategy.ClocksWithAdvances(20, TimeSpan.FromMinutes(1), CreateClock, allowBackward: false);

        var samples =
            strategy.WithSeed(1UL).Sample(10);

        Assert.All(samples, static sample =>
            Assert.All(sample.Advances, static jump =>
                Assert.True(jump >= TimeSpan.Zero, $"Expected non-negative jump, got {jump}")));
    }

    [Fact]
    public void ClocksWithAdvances_WithBackward_SomeAdvancesAreNegative()
    {
        var strategy =
            Strategy.ClocksWithAdvances(10, TimeSpan.FromMinutes(1), CreateClock, allowBackward: true);

        var samples =
            strategy.WithSeed(42UL).Sample(30);

        var anyNegative = samples.Any(static s => s.Advances.Any(static j => j < TimeSpan.Zero));
        Assert.True(anyNegative, "Expected at least one negative advance across 30 samples with allowBackward: true");
    }

    [Fact]
    public void ClocksWithAdvances_MaxJumpRespected()
    {
        var maxJump = TimeSpan.FromSeconds(30);
        var strategy =
            Strategy.ClocksWithAdvances(10, maxJump, CreateClock, allowBackward: true);

        var samples =
            strategy.WithSeed(1UL).Sample(20);

        Assert.All(samples, sample =>
            Assert.All(sample.Advances, jump =>
                Assert.True(jump.Duration() <= maxJump, $"Jump {jump} exceeds maxJump {maxJump}")));
    }

    [Fact]
    public void ClocksWithAdvances_WithBackward_CanMoveTheClock()
    {
        var (clock, advances) = Strategy.ClocksWithAdvances(10, TimeSpan.FromMinutes(1), CreateClock, allowBackward: true).WithSeed(42UL).Sample();
        var expected = clock.GetUtcNow() + TimeSpan.FromTicks(advances.Sum(static step => step.Ticks));

        foreach (var step in advances)
        {
            clock.AdjustTime(clock.GetUtcNow() + step);
        }

        Assert.Contains(advances, static step => step < TimeSpan.Zero);
        Assert.Equal(expected, clock.GetUtcNow());
        Assert.Throws<ArgumentOutOfRangeException>(() => clock.Advance(TimeSpan.FromTicks(-1))); // why the docs use AdjustTime
    }

    [Fact]
    public void Clocks_ProducesVariety()
    {
        var clocks = Strategy.Clocks(CreateClock).WithSeed(1UL).Sample(20);

        Assert.True(clocks.Select(static clock => clock.GetUtcNow()).Distinct().Count() >= 3);
    }

    private static FakeTimeProvider CreateClock(DateTimeOffset start)
    {
        return new(start);
    }
}
