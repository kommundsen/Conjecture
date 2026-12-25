// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using Conjecture.Core;
using Conjecture.Core.Internal;

namespace Conjecture.Core.Tests.Strategies.Recursive;

public class ExprTreeTests
{
    private abstract class Expr { }

    private sealed class Literal(int value) : Expr
    {
        internal int Value { get; } = value;
    }

    private sealed class Add(Expr left, Expr right) : Expr
    {
        internal Expr Left { get; } = left;
        internal Expr Right { get; } = right;
    }

    private sealed class Mul(Expr left, Expr right) : Expr
    {
        internal Expr Left { get; } = left;
        internal Expr Right { get; } = right;
    }

    private static int Eval(Expr expr)
    {
        return expr switch
        {
            Literal lit => lit.Value,
            Add add => Eval(add.Left) + Eval(add.Right),
            Mul mul => Eval(mul.Left) * Eval(mul.Right),
            _ => throw new InvalidOperationException($"Unknown Expr: {expr.GetType().Name}"),
        };
    }

    // Planted bug: Mul uses subtraction instead of multiplication.
    // Mul(Literal(0), Literal(1)) => 0 - 1 = -1 < 0, violating eval >= 0.
    private static int FaultyEval(Expr expr)
    {
        return expr switch
        {
            Literal lit => lit.Value,
            Add add => FaultyEval(add.Left) + FaultyEval(add.Right),
            Mul mul => FaultyEval(mul.Left) - FaultyEval(mul.Right),
            _ => throw new InvalidOperationException($"Unknown Expr: {expr.GetType().Name}"),
        };
    }

    private static int ExprDepth(Expr expr)
    {
        return expr switch
        {
            Literal => 0,
            Add add => 1 + Math.Max(ExprDepth(add.Left), ExprDepth(add.Right)),
            Mul mul => 1 + Math.Max(ExprDepth(mul.Left), ExprDepth(mul.Right)),
            _ => throw new InvalidOperationException($"Unknown Expr: {expr.GetType().Name}"),
        };
    }

    private static Strategy<Expr> ExprStrategy(int maxDepth)
    {
        var baseCase = Strategy.Integers<int>(0, 10).Select(n => (Expr)new Literal(n));
        return Strategy.Recursive<Expr>(
            baseCase,
            self => Strategy.OneOf(
                baseCase,
                Strategy.Tuples(self, self).Select(t => (Expr)new Add(t.Item1, t.Item2)),
                Strategy.Tuples(self, self).Select(t => (Expr)new Mul(t.Item1, t.Item2))),
            maxDepth);
    }

    [Property]
    [Sample(0)]
    [Sample(1)]
    [Sample(5)]
    public void ExprTree_AllGeneratedTrees_HaveDepthAtMostMaxDepth([From<Depths>] int maxDepth)
    {
        var strategy = ExprStrategy(maxDepth);
        Assert.All(strategy.WithSeed(1UL).Sample(200), expr =>
            Assert.True(ExprDepth(expr) <= maxDepth,
                $"Generated tree depth {ExprDepth(expr)} exceeds maxDepth {maxDepth}"));
    }

    [Fact]
    public async Task ExprTree_FaultyEval_FindsCounterexample()
    {
        ConjectureSettings settings = new() { MaxExamples = 200, Seed = 1UL };
        var strategy = ExprStrategy(maxDepth: 5);

        var result = await TestRunner.Run(settings, data =>
        {
            var expr = strategy.Generate(data);
            if (FaultyEval(expr) < 0)
            {
                throw new InvalidOperationException($"FaultyEval({expr.GetType().Name}) < 0");
            }
        });

        Assert.False(result.Passed);
        Assert.NotNull(result.Counterexample);
    }

    [Fact]
    public async Task ExprTree_SignedLiteralBug_ShrinksToBaseCase()
    {
        // Reducing the depth-selection node to 0 always yields a failing Literal(negative),
        // so the shrinker reaches depth 0 without needing to restructure multiple IR nodes.
        ConjectureSettings settings = new() { MaxExamples = 200, Seed = 1UL };
        var signedBase = Strategy.Integers<int>(-10, 10).Select(n => (Expr)new Literal(n));
        var signedStrategy = Strategy.Recursive<Expr>(
            signedBase,
            self => Strategy.OneOf(
                signedBase,
                Strategy.Tuples(self, self).Select(t => (Expr)new Add(t.Item1, t.Item2)),
                Strategy.Tuples(self, self).Select(t => (Expr)new Mul(t.Item1, t.Item2))),
            maxDepth: 5);
        int? lastFailingDepth = null;

        var result = await TestRunner.Run(settings, data =>
        {
            var expr = signedStrategy.Generate(data);
            if (Eval(expr) < 0)
            {
                lastFailingDepth = ExprDepth(expr);
                throw new InvalidOperationException("eval < 0");
            }
        });

        Assert.False(result.Passed);
        Assert.NotNull(lastFailingDepth);
        Assert.True(lastFailingDepth <= 1,
            $"Shrunk tree depth {lastFailingDepth} should be 0 (Literal) or 1 (single-level)");
    }

    [Fact]
    public async Task ExprTree_WithMaxDepth20_DoesNotStackOverflow()
    {
        ConjectureSettings settings = new() { MaxExamples = 100, Seed = 7UL };
        var strategy = ExprStrategy(maxDepth: 20);

        var result = await TestRunner.Run(settings, data =>
        {
            var expr = strategy.Generate(data);
            _ = Eval(expr);
        });

        Assert.True(result.Passed);
    }

    private sealed class Depths : IStrategyProvider<int>
    {
        public Strategy<int> Create()
        {
            return Strategy.Integers<int>(0, 10);
        }
    }
}
