// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using Conjecture;
using Conjecture.Internal;

namespace Conjecture.Core.Tests.Strategies;

public class TupleStrategy3And4Tests
{
    private static ConjectureData MakeData(ulong seed = 42UL) =>
        ConjectureData.ForGeneration(new SplittableRandom(seed));

    [Fact]
    public void Tuples3_ProducesTupleWithCorrectTypes()
    {
        var strategy = Strategy.Tuples(Strategy.Integers<int>(), Strategy.Booleans(), Strategy.Integers<byte>());
        var data = MakeData();
        var (n, b, bt) = strategy.Generate(data);
        Assert.IsType<int>(n);
        Assert.IsType<bool>(b);
        Assert.IsType<byte>(bt);
    }

    [Fact]
    public void Tuples3_AllComponentsVary()
    {
        var strategy = Strategy.Tuples(Strategy.Integers<int>(), Strategy.Booleans(), Strategy.Integers<short>());
        var ints = new HashSet<int>();
        var bools = new HashSet<bool>();
        var shorts = new HashSet<short>();
        for (var i = 0; i < 100; i++)
        {
            var data = MakeData((ulong)i);
            var (n, b, s) = strategy.Generate(data);
            ints.Add(n);
            bools.Add(b);
            shorts.Add(s);
        }
        Assert.True(ints.Count > 1, "First component should vary across seeds");
        Assert.Equal(2, bools.Count);
        Assert.True(shorts.Count > 1, "Third component should vary across seeds");
    }

    [Fact]
    public void Tuples3_DeterministicWithSameSeed()
    {
        var strategy = Strategy.Tuples(Strategy.Integers<int>(), Strategy.Booleans(), Strategy.Integers<short>());
        var (n1, b1, s1) = strategy.Generate(MakeData(99UL));
        var (n2, b2, s2) = strategy.Generate(MakeData(99UL));
        Assert.Equal(n1, n2);
        Assert.Equal(b1, b2);
        Assert.Equal(s1, s2);
    }

    [Fact]
    public void Tuples4_ProducesTupleWithCorrectTypes()
    {
        var strategy = Strategy.Tuples(Strategy.Integers<int>(), Strategy.Booleans(), Strategy.Integers<byte>(), Strategy.Integers<short>());
        var data = MakeData();
        var (n, b, bt, s) = strategy.Generate(data);
        Assert.IsType<int>(n);
        Assert.IsType<bool>(b);
        Assert.IsType<byte>(bt);
        Assert.IsType<short>(s);
    }

    [Fact]
    public void Tuples4_AllComponentsVary()
    {
        var strategy = Strategy.Tuples(Strategy.Integers<int>(), Strategy.Booleans(), Strategy.Integers<short>(), Strategy.Integers<long>());
        var ints = new HashSet<int>();
        var bools = new HashSet<bool>();
        var shorts = new HashSet<short>();
        var longs = new HashSet<long>();
        for (var i = 0; i < 100; i++)
        {
            var data = MakeData((ulong)i);
            var (n, b, s, l) = strategy.Generate(data);
            ints.Add(n);
            bools.Add(b);
            shorts.Add(s);
            longs.Add(l);
        }
        Assert.True(ints.Count > 1, "First component should vary across seeds");
        Assert.Equal(2, bools.Count);
        Assert.True(shorts.Count > 1, "Third component should vary across seeds");
        Assert.True(longs.Count > 1, "Fourth component should vary across seeds");
    }

    [Fact]
    public void Tuples4_DeterministicWithSameSeed()
    {
        var strategy = Strategy.Tuples(Strategy.Integers<int>(), Strategy.Booleans(), Strategy.Integers<short>(), Strategy.Integers<long>());
        var (n1, b1, s1, l1) = strategy.Generate(MakeData(99UL));
        var (n2, b2, s2, l2) = strategy.Generate(MakeData(99UL));
        Assert.Equal(n1, n2);
        Assert.Equal(b1, b2);
        Assert.Equal(s1, s2);
        Assert.Equal(l1, l2);
    }

    [Fact]
    public void Tuples_WithoutAStrategy_ThrowAtOnce()
    {
        Assert.Throws<ArgumentNullException>("third", static () => Strategy.Tuples(Strategy.Booleans(), Strategy.Booleans(), (Strategy<int>)null!));
        Assert.Throws<ArgumentNullException>("first", static () => Strategy.Tuples((Strategy<int>)null!, Strategy.Booleans(), Strategy.Booleans(), Strategy.Booleans()));
    }
}