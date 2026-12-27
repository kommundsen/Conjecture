// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using Conjecture.Internal;

namespace Conjecture.Core.Tests.Internal;

public sealed class RangeStrategiesTests
{
    [Fact]
    public void InRange_LargeNumbers_AreExact()
    {
        Assert.All(Sample<long>(9007199254740993, 9007199254740993), static n => Assert.Equal(9007199254740993, n));
        Assert.All(Sample<ulong>(ulong.MaxValue - 1, ulong.MaxValue), static n => Assert.InRange(n, ulong.MaxValue - 1, ulong.MaxValue));
        Assert.All(Sample<decimal>("0.1", "0.1000000000000000000000000001"), static n => Assert.InRange(n, 0.1m, 0.1000000000000000000000000001m));
        Assert.All(Sample<Int128>("170141183460469231731687303715884105726", "170141183460469231731687303715884105727"), static n => Assert.True(n >= Int128.MaxValue - 1));
    }

    [Fact]
    public void InRange_Times_StayInTheRange()
    {
        Assert.All(Sample<DateOnly>("2026-01-01", "2026-01-31"), static d => Assert.InRange(d, new(2026, 1, 1), new(2026, 1, 31)));
        Assert.All(Sample<TimeOnly>("09:00", "17:00"), static t => Assert.InRange(t, new(9, 0), new(17, 0)));
        Assert.All(Sample<TimeSpan>("-01:00:00", "01:00:00"), static t => Assert.InRange(t, TimeSpan.FromHours(-1), TimeSpan.FromHours(1)));
        Assert.All(Sample<DateTimeOffset>("2026-01-01", "2026-01-02"), static d => Assert.InRange(d, new(2026, 1, 1, 0, 0, 0, default), new(2026, 1, 2, 0, 0, 0, default)));
        Assert.All(Sample<DateTime>("2026-01-01T00:00:00Z", "2026-01-02T00:00:00Z"), static d => Assert.Equal(DateTimeKind.Utc, d.Kind));
    }

    [Fact]
    public void InRange_LimitThatTheTypeDoesNotHave_LeavesOutNothing()
    {
        Assert.Contains(Sample<byte>(-10L, 1000L), static n => n > 200);
        Assert.All(Sample<int>(0.5, 2.5), static n => Assert.InRange(n, 1, 2));
        Assert.All(Sample<Half>(1L, 2L), static n => Assert.InRange(n, (Half)1, (Half)2));
    }

    [Fact]
    public void InRange_WrongLimits_Throw()
    {
        Assert.Contains("needs text", Assert.Throws<ArgumentException>(static () => Sample<DateOnly>(1L, 2L)).Message);
        Assert.Throws<FormatException>(static () => Sample<DateOnly>("soon", "later"));
        Assert.Throws<ArgumentOutOfRangeException>(static () => Sample<int>(2L, 1L));
        Assert.Throws<NotSupportedException>(static () => Sample<Guid>(1L, 2L));
    }

    // C# must choose the constructor that keeps the number.
    [Fact]
    public void Attribute_KeepsTheTypeOfTheLimits()
    {
        Assert.Equal(1L, new StrategyRangeAttribute(1, 2).Min);
        Assert.Equal(ulong.MaxValue, new StrategyRangeAttribute(0, ulong.MaxValue).Max);
        Assert.Equal(0.5, new StrategyRangeAttribute(0, 0.5).Max);
        Assert.Equal("23:59", new StrategyRangeAttribute("00:00", "23:59").Max);
    }

    private static IReadOnlyList<T> Sample<T>(object min, object max)
    {
        return Conjecture.Generated.StrategyRegistry.InRange<T>(min, max).WithSeed(1).Sample(100);
    }
}