// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Numerics;

using Xunit;

namespace Conjecture.SelfTests;

/// <summary>Values stay between any two limits.</summary>
public class RangeSelfTests
{
    [Fact]
    public async Task Integers_AnyLimits_StayInRange()
    {
        await StaysInRange(Strategy.For<sbyte>(), Strategy.Integers);
        await StaysInRange(Strategy.For<int>(), Strategy.Integers);
        await StaysInRange(Strategy.For<long>(), Strategy.Integers);
        await StaysInRange(Strategy.For<ulong>(), Strategy.Integers);
        await StaysInRange(Strategy.For<Int128>(), Strategy.Integers);
        await StaysInRange(Strategy.For<UInt128>(), Strategy.Integers);
        await StaysInRange(Strategy.For<BigInteger>(), Strategy.Integers);
    }

    [Fact]
    public async Task Fractions_AnyLimits_StayInRange()
    {
        await StaysInRange(Strategy.Doubles().Where(double.IsFinite), Strategy.Doubles);
        await StaysInRange(Strategy.Floats().Where(float.IsFinite), Strategy.Floats);
        await StaysInRange(Strategy.Halves().Where(Half.IsFinite), Strategy.Halves);
        await StaysInRange(Strategy.Decimals(), Strategy.Decimals);
    }

    [Fact]
    public async Task Times_AnyLimits_StayInRange()
    {
        await StaysInRange(Strategy.DateTimes(), Strategy.DateTimes);
        await StaysInRange(Strategy.DateTimeOffsets(), Strategy.DateTimeOffsets);
        await StaysInRange(Strategy.TimeSpans(), Strategy.TimeSpans);
        await StaysInRange(Strategy.DateOnlys(), Strategy.DateOnlys);
        await StaysInRange(Strategy.TimeOnlys(), Strategy.TimeOnlys);
        await StaysInRange(Strategy.Runes(), Strategy.Runes);
    }

    private static Task StaysInRange<T>(Strategy<T> limits, Func<T, T, Strategy<T>> create)
        where T : IComparable<T>
    {
        return Property.ForAll(Strategy.Tuples(limits, limits, Strategy.Integers<ulong>()), x =>
        {
            (var low, var high) = x.Item1.CompareTo(x.Item2) <= 0 ? (x.Item1, x.Item2) : (x.Item2, x.Item1);

            Assert.All(create(low, high).WithSeed(x.Item3).Sample(10), value =>
            {
                Assert.True(value.CompareTo(low) >= 0);
                Assert.True(value.CompareTo(high) <= 0);
            });
            Assert.All(create(low, low).WithSeed(x.Item3).Sample(3), value => Assert.Equal(0, value.CompareTo(low)));
        });
    }
}