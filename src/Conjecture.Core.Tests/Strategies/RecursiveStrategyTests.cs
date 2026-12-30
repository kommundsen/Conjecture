// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using Conjecture.Internal;

namespace Conjecture.Core.Tests.Strategies;

public class RecursiveStrategyTests
{
    private static ConjectureData MakeData(ulong seed = 42UL)
    {
        return ConjectureData.ForGeneration(new SplittableRandom(seed));
    }

    private static RecursiveStrategy<int> IntRecursive(int maxDepth)
    {
        return new(Strategy.Constant(0),
            self => Strategy.OneOf(Strategy.Constant(0), self.Select(n => n + 1)),
            maxDepth);
    }

    [Fact]
    public void RecursiveStrategy_WithMaxDepth3_GeneratesValuesIn0To3()
    {
        var strategy = IntRecursive(3);
        HashSet<int> seen = [];

        for (ulong seed = 0; seed < 50; seed++)
        {
            var data = MakeData(seed);
            for (var i = 0; i < 20; i++)
            {
                var value = strategy.Generate(data);
                Assert.InRange(value, 0, 3);
                seen.Add(value);
            }
        }

        HashSet<int> expected = [0, 1, 2, 3];
        Assert.Equal(expected, seen);
    }

    [Fact]
    public void RecursiveStrategy_AtMaxDepth0_OnlyReturnsBaseCase()
    {
        var strategy = IntRecursive(0);
        var data = MakeData();

        for (var i = 0; i < 50; i++)
        {
            Assert.Equal(0, strategy.Generate(data));
        }
    }

    [Fact]
    public void RecursiveStrategy_AtMaxDepth1_GeneratesValuesIn0To1()
    {
        var strategy = IntRecursive(1);
        var data = MakeData();

        for (var i = 0; i < 200; i++)
        {
            Assert.InRange(strategy.Generate(data), 0, 1);
        }
    }

    [Fact]
    public void RecursiveStrategy_WhenDepthIsZero_ReturnsBaseCase()
    {
        var strategy = IntRecursive(3);
        // Force depth = 0 via recorded stream — simulates shrunken counterexample
        var data = ConjectureData.ForRecord([IRNode.ForInteger(0UL, 0UL, 3UL)]);

        var result = strategy.Generate(data);

        Assert.Equal(0, result);
    }

    [Fact]
    public void RecursiveStrategy_NegativeMaxDepth_ThrowsArgumentOutOfRangeException()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new RecursiveStrategy<int>(Strategy.Constant(0), self => self, -1));
    }

    [Fact]
    public void RecursiveStrategy_WhenBaseCaseThrowsAssumption_PropagatesException()
    {
        var badBase = Strategy.Constant(0).Where(_ => false);
        RecursiveStrategy<int> strategy = new(badBase, self => self, 0);
        var data = MakeData();

        Assert.Throws<UnsatisfiedAssumptionException>(() => strategy.Generate(data));
    }

    [Fact]
    public void RecursiveStrategy_WithComplexType_GeneratesValidExprTrees()
    {
        var numStrategy = Strategy.Constant<Expr>(new Num(1));
        RecursiveStrategy<Expr> strategy = new(
            numStrategy,
            self => Strategy.OneOf(numStrategy, self.Select(e => (Expr)new Add(e, e))),
            maxDepth: 3);
        var data = MakeData();

        for (var i = 0; i < 100; i++)
        {
            var expr = strategy.Generate(data);
            Assert.InRange(ExprDepth(expr), 0, 3);
        }
    }

    private static int ExprDepth(Expr expr)
    {
        return expr switch
        {
            Num => 0,
            Add add => 1 + Math.Max(ExprDepth(add.Left), ExprDepth(add.Right)),
            _ => throw new InvalidOperationException($"Unknown Expr type: {expr.GetType().Name}")
        };
    }

    [Fact]
    public void RecursiveStrategy_AtMaxDepth10_GeneratesValuesIn0To10()
    {
        var strategy = IntRecursive(10);
        HashSet<int> seen = [];

        for (ulong seed = 0; seed < 20; seed++)
        {
            var data = MakeData(seed);
            for (var i = 0; i < 10; i++)
            {
                var value = strategy.Generate(data);
                Assert.InRange(value, 0, 10);
                seen.Add(value);
            }
        }

        Assert.NotEmpty(seen);
    }

    [Fact]
    public void RecursiveStrategy_Depth5_AllocatesAtMost256BytesPerGenerate()
    {
        var strategy = IntRecursive(5);
        // Force depth = 5; remaining draws come from the always-recurse branch (OneOf picks index 1 each level)
        var data = ConjectureData.ForRecord(
        [
            IRNode.ForInteger(5UL, 0UL, 5UL), // depth draw
            IRNode.ForInteger(1UL, 0UL, 1UL), // level 5 OneOf → recurse
            IRNode.ForInteger(1UL, 0UL, 1UL), // level 4 OneOf → recurse
            IRNode.ForInteger(1UL, 0UL, 1UL), // level 3 OneOf → recurse
            IRNode.ForInteger(1UL, 0UL, 1UL), // level 2 OneOf → recurse
            IRNode.ForInteger(1UL, 0UL, 1UL), // level 1 OneOf → recurse
            IRNode.ForInteger(0UL, 0UL, 0UL), // base-case Constant(0)
        ]);

        // Warm up JIT so first-call allocations don't pollute the measurement
        var warmup = IntRecursive(5);
        var warmupData = MakeData(0UL);
        warmup.Generate(warmupData);

        var before = GC.GetAllocatedBytesForCurrentThread();
        var result = strategy.Generate(data);
        var after = GC.GetAllocatedBytesForCurrentThread();

        var allocBytes = after - before;
        Assert.InRange(result, 0, 5);
        Assert.True(allocBytes <= 256,
            $"Expected <= 256 bytes allocated per Generate at depth 5, but got {allocBytes} bytes.");
    }

    private abstract class Expr { }
    private sealed class Num(int value) : Expr { internal int Value { get; } = value; }
    private sealed class Add(Expr left, Expr right) : Expr
    {
        internal Expr Left { get; } = left;
        internal Expr Right { get; } = right;
    }
}