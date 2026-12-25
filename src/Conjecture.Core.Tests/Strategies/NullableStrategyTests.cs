// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using Conjecture;
using Conjecture.Internal;

namespace Conjecture.Core.Tests.Strategies;

public class NullableStrategyTests
{
    private static ConjectureData MakeData(ulong seed = 42UL) =>
        ConjectureData.ForGeneration(new SplittableRandom(seed));

    [Fact]
    public void GenNullable_ProducesBothNullAndNonNull()
    {
        var strategy = Strategy.Integers<int>().OrNull();
        var data = MakeData();
        var seenNull = false;
        var seenNonNull = false;

        for (var i = 0; i < 1000; i++)
        {
            var value = strategy.Generate(data);
            if (value is null) { seenNull = true; }
            else { seenNonNull = true; }
            if (seenNull && seenNonNull) { break; }
        }

        Assert.True(seenNull, "Gen.Nullable never produced null");
        Assert.True(seenNonNull, "Gen.Nullable never produced non-null");
    }

    [Fact]
    public void OrNull_ProducesBothNullAndNonNull()
    {
        var strategy = Strategy.Integers<int>().OrNull();
        var data = MakeData();
        var seenNull = false;
        var seenNonNull = false;

        for (var i = 0; i < 1000; i++)
        {
            var value = strategy.Generate(data);
            if (value is null) { seenNull = true; }
            else { seenNonNull = true; }
            if (seenNull && seenNonNull) { break; }
        }

        Assert.True(seenNull, "OrNull() never produced null");
        Assert.True(seenNonNull, "OrNull() never produced non-null");
    }

    [Fact]
    public void GenNullable_NonNullValuesComefromInnerStrategy()
    {
        var inner = Strategy.Integers<int>(min: 100, max: 100);
        var strategy = inner.OrNull();
        var data = MakeData();

        for (var i = 0; i < 200; i++)
        {
            var value = strategy.Generate(data);
            if (value is not null)
            {
                Assert.Equal(100, value.Value);
            }
        }
    }

    [Fact]
    public void OrNull_NonNullValuesComefromInnerStrategy()
    {
        var strategy = Strategy.Integers<int>(min: 100, max: 100).OrNull();
        var data = MakeData();

        for (var i = 0; i < 200; i++)
        {
            var value = strategy.Generate(data);
            if (value is not null)
            {
                Assert.Equal(100, value.Value);
            }
        }
    }

    [Fact]
    public void GenNullable_NullProbabilityIsApproximately10Percent()
    {
        var strategy = Strategy.Integers<int>().OrNull();
        var data = MakeData(seed: 12345UL);
        var nullCount = 0;
        const int trials = 1000;

        for (var i = 0; i < trials; i++)
        {
            if (strategy.Generate(data) is null)
            {
                nullCount++;
            }
        }

        var nullRate = (double)nullCount / trials;
        Assert.InRange(nullRate, 0.03, 0.20);
    }

    [Fact]
    public void OrNull_ReferenceType_GeneratesNullAndValues()
    {
        var values = Strategy.Strings(minLength: 1).OrNull().WithSeed(42UL).Sample(200);

        Assert.Contains(values, static value => value is null);
        Assert.Contains(values, static value => value is { Length: > 0 });
    }
}
