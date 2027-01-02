// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Collections.Immutable;

using Conjecture.Generated;
using Conjecture.Internal;

namespace Conjecture.Core.Tests.Internal.Shrinker;

/// <summary>Values inside others of the same kind, with all passes and many seeds.</summary>
public class UseInnerValuePassTests
{
    private const int Seeds = 60;

    private static readonly Strategy<Term> Numbers = Strategy.Integers(0, 100).Select(static n => (Term)new Number(n));

    private static async Task<List<string>> ShrinkWithManySeeds<T>(Strategy<T> strategy, Func<T, bool> fails)
    {
        List<string> smallest = [];
        for (var seed = 1UL; seed <= Seeds; seed++)
        {
            ConjectureSettings settings = new() { Seed = seed, SaveExamples = false, ExplainFailures = false };
            var result = await TestRunner.Run(settings, data =>
            {
                if (fails(strategy.Generate(data)))
                {
                    throw new InvalidOperationException("fails");
                }
            });

            if (!result.Passed)
            {
                Assert.Null(result.ShrinkingError);
                smallest.Add(strategy.Generate(ConjectureData.ForRecord(result.Counterexample!))!.ToString()!);
            }
        }

        Assert.NotEmpty(smallest);
        return [.. smallest.Distinct().Order(StringComparer.Ordinal)];
    }

    private static Strategy<Term> Recursive()
    {
        return Strategy.Recursive(Numbers, static self => Strategy.OneOf(
            Numbers,
            Strategy.Tuples(self, self).Select(static t => (Term)new Add(t.Item1, t.Item2)),
            self.Select(static t => (Term)new Negate(t))));
    }

    [Fact]
    public async Task Recursive_LosesLevelsAroundTheFailure()
    {
        var smallest = await ShrinkWithManySeeds(Recursive(), static term => All(term).Any(static t => t is Negate { Inner: Negate }));

        Assert.Equal(["--0"], smallest);
    }

    [Fact]
    public async Task RecursiveWithWeights_LosesLevelsAroundTheFailure()
    {
        var strategy = Strategy.Recursive(Numbers, static self => Strategy.OneOf(
            (1, Numbers),
            (4, Strategy.Tuples(self, self).Select(static t => (Term)new Add(t.Item1, t.Item2))),
            (4, self.Select(static t => (Term)new Negate(t)))));

        var smallest = await ShrinkWithManySeeds(strategy, static term => All(term).Any(static t => t is Negate { Inner: Negate }));

        Assert.Equal(["--0"], smallest);
    }

    [Fact]
    public async Task RecursiveInAList_LosesLevelsAroundTheFailure()
    {
        var strategy = Strategy.Lists(Recursive(), 0, 5).Select(static terms => string.Join(", ", terms));

        var smallest = await ShrinkWithManySeeds(strategy, static terms => terms.Contains("--", StringComparison.Ordinal));

        Assert.Equal(["--0"], smallest);
    }

    // Inside the outer declaration there are more variables to choose from, so the same choice has another number there.
    [Fact]
    public async Task MethodThatCallsItself_KeepsTheVariablesOfTheInnerTerm()
    {
        var smallest = await ShrinkWithManySeeds(
            Terms(isNumber: true, [], 4), static term => All(term).Any(static t => t is IsLess { Left: Variable, Right: Variable }));

        Assert.All(smallest, static term => Assert.Equal(2, term.Split("let").Length - 1));
    }

    [Fact]
    public async Task ComposeThatUsesItself_LosesLevelsAroundTheFailure()
    {
        Strategy<Node?>? deeper = null;
        var nodes = Strategy.Compose<Node?>(ctx => new Node(
            ctx.Generate(Strategy.Integers(0, 9)),
            ctx.Generate(StrategyRegistry.Nested(() => deeper!, static () => Strategy.Constant<Node?>(null))),
            ctx.Generate(StrategyRegistry.Nested(() => deeper!, static () => Strategy.Constant<Node?>(null)))));
        deeper = nodes;

        var smallest = await ShrinkWithManySeeds(nodes, static node => AllNodes(node).Any(static n => n.Left is null && n.Value < n.Right?.Value));

        Assert.Equal(["(0, , (1, , ))"], smallest);
    }

    [Fact]
    public async Task EqualParts_ReachTheSimplestOnes()
    {
        // Lowering the number of levels must not move the values of the parts to other places.
        var smallest = await ShrinkWithManySeeds(
            Recursive(), static term => All(term).Any(static t => t is Add { Left: Negate { Inner: Number { Value: 7 } } left } add && left == add.Right));

        Assert.Equal(["(-7 + -7)"], smallest);
    }

    // At the deepest level, these strategies draw no choice whether to go deeper, and further out they do.
    [Fact]
    public async Task MethodThatStopsBeforeItChooses_LosesLevelsAroundTheFailure()
    {
        var strategy = Strategy.Compose(static ctx => Sums(ctx, 4));

        var smallest = await ShrinkWithManySeeds(
            strategy,
            static term => All(term).Any(static t => t is Add { Left: Number { Value: >= 50 }, Right: Number { Value: >= 50 } }));

        Assert.Equal(["(50 + 50)"], smallest);
    }

    [Fact]
    public async Task MethodWithSeveralKinds_LosesLevelsAroundTheFailure()
    {
        var strategy = Strategy.Compose(static ctx => NegatedSums(ctx, 4));

        var smallest = await ShrinkWithManySeeds(
            strategy, static term => All(term).Any(static t => t is Negate { Inner: Add }));

        Assert.Equal(["-(0 + 0)"], smallest);
    }

    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    public async Task LoopThatDrawsAChoiceBeforeEachPart_LosesThePartsItDoesNotNeed(int mostParts)
    {
        var strategy = Strategy.Compose(ctx => Items(ctx, mostParts, 3));

        var smallest = await ShrinkWithManySeeds(
            strategy, static item => AllItems(item).Any(static i => i.Parts.Count(static p => p.Value >= 7) >= 2));

        Assert.Equal(["0[7 7]"], smallest);
    }

    [Fact]
    public async Task MethodWithTwoChoicesAfterTheValue_LosesLevelsAroundTheDeepestParts()
    {
        var strategy = Strategy.Compose(static ctx => Pair(ctx, 4));

        var smallest = await ShrinkWithManySeeds(
            strategy, static item => AllItems(item).Any(static i => i.Parts.Count(static p => p.Value >= 7) == 2));

        Assert.Equal(["0[7 7]"], smallest);
    }

    [Fact]
    public async Task TryReduce_WithoutValuesInOthers_RunsNothing()
    {
        var strategy = Strategy.Lists(Strategy.OneOf(Strategy.Integers(0, 9), Strategy.Integers(10, 99)), 3, 3);
        var data = ConjectureData.ForGeneration(new SplittableRandom(1UL));
        strategy.Generate(data);
        var runs = 0;
        ShrinkState state = new(data.IRNodes, candidate =>
        {
            runs++;
            var replay = ConjectureData.ForShrinking(candidate);
            strategy.Generate(replay);
            return new ValueTask<ShrinkAttempt>(new ShrinkAttempt(Status.Interesting, replay.IRNodes, replay.Collections, replay.Nested));
        });
        await state.FindCollections();

        Assert.Equal(3, state.Nested.Values.Length);
        Assert.False(await new UseInnerValuePass().TryReduce(state));
        Assert.Equal(1, runs);
    }

    /// <summary>The way that the guide on recursive structures shows, for code with types and variables.</summary>
    private static Strategy<Term> Terms(bool isNumber, ImmutableList<Variable> scope, int depth)
    {
        List<Strategy<Term>> options = [isNumber ? Numbers : Strategy.Booleans().Select(static b => (Term)new Truth(b))];
        Variable[] variables = [.. scope.Where(v => v.IsNumber == isNumber)];
        if (variables.Length > 0)
        {
            options.Add(Strategy.ElementOf(variables).Select(static v => (Term)v));
        }

        if (depth > 0)
        {
            options.Add(Strategy.Compose<Term>(ctx =>
            {
                Variable variable = new($"x{scope.Count}", ctx.Generate(Strategy.Booleans()));
                var value = ctx.Generate(Terms(variable.IsNumber, scope, depth - 1));
                return new Let(variable, value, ctx.Generate(Terms(isNumber, scope.Add(variable), depth - 1)));
            }));
        }

        if (depth > 0 && !isNumber)
        {
            options.Add(Strategy.Compose<Term>(ctx =>
                new IsLess(ctx.Generate(Terms(true, scope, depth - 1)), ctx.Generate(Terms(true, scope, depth - 1)))));
        }

        return Strategy.OneOf([.. options]);
    }

    private static Term Sums(IGenerationContext ctx, int depth)
    {
        return ctx.Generate<Term>(inner => depth > 0 && inner.Generate(Strategy.Booleans())
            ? new Add(Sums(inner, depth - 1), Sums(inner, depth - 1))
            : inner.Generate(Numbers));
    }

    private static Term NegatedSums(IGenerationContext ctx, int depth)
    {
        return ctx.Generate<Term>(inner =>
        {
            var kind = depth > 0 ? inner.Generate(Strategy.Integers(0, 2)) : 0;
            return kind switch
            {
                1 => new Negate(NegatedSums(inner, depth - 1)),
                2 => new Add(NegatedSums(inner, depth - 1), NegatedSums(inner, depth - 1)),
                _ => inner.Generate(Numbers),
            };
        });
    }

    private static Item Items(IGenerationContext ctx, int mostParts, int depth)
    {
        return ctx.Generate<Item>(inner =>
        {
            var value = inner.Generate(Strategy.Integers(0, 9));
            List<Item> parts = [];
            while (depth > 0 && parts.Count < mostParts && inner.Generate(Strategy.Booleans()))
            {
                parts.Add(Items(inner, mostParts, depth - 1));
            }

            return new Item(value, parts);
        });
    }

    private static Item Pair(IGenerationContext ctx, int depth)
    {
        return ctx.Generate<Item>(inner =>
        {
            var value = inner.Generate(Strategy.Integers(0, 9));
            List<Item> parts = [];
            if (depth > 0 && inner.Generate(Strategy.Booleans()))
            {
                parts.Add(Pair(inner, depth - 1));
            }

            if (depth > 0 && inner.Generate(Strategy.Booleans()))
            {
                parts.Add(Pair(inner, depth - 1));
            }

            return new Item(value, parts);
        });
    }

    private static IEnumerable<Item> AllItems(Item item)
    {
        return item.Parts.SelectMany(AllItems).Prepend(item);
    }

    private static IEnumerable<Term> All(Term term)
    {
        return term switch
        {
            Add add => [term, .. All(add.Left), .. All(add.Right)],
            Negate negate => [term, .. All(negate.Inner)],
            IsLess isLess => [term, .. All(isLess.Left), .. All(isLess.Right)],
            Let let => [term, .. All(let.Value), .. All(let.Body)],
            _ => [term],
        };
    }

    private static IEnumerable<Node> AllNodes(Node? node)
    {
        return node is null ? [] : [node, .. AllNodes(node.Left), .. AllNodes(node.Right)];
    }

    private abstract record Term;

    private sealed record Item(int Value, IReadOnlyList<Item> Parts)
    {
        public override string ToString()
        {
            return Parts.Count == 0 ? $"{Value}" : $"{Value}[{string.Join(" ", Parts)}]";
        }
    }

    private sealed record Number(int Value) : Term
    {
        public override string ToString()
        {
            return $"{Value}";
        }
    }

    private sealed record Truth(bool Value) : Term
    {
        public override string ToString()
        {
            return $"{Value}";
        }
    }

    private sealed record Variable(string Name, bool IsNumber) : Term
    {
        public override string ToString()
        {
            return Name;
        }
    }

    private sealed record Negate(Term Inner) : Term
    {
        public override string ToString()
        {
            return $"-{Inner}";
        }
    }

    private sealed record Add(Term Left, Term Right) : Term
    {
        public override string ToString()
        {
            return $"({Left} + {Right})";
        }
    }

    private sealed record IsLess(Term Left, Term Right) : Term
    {
        public override string ToString()
        {
            return $"({Left} < {Right})";
        }
    }

    private sealed record Let(Variable Variable, Term Value, Term Body) : Term
    {
        public override string ToString()
        {
            return $"let {Variable} = {Value} in {Body}";
        }
    }

    private sealed record Node(int Value, Node? Left, Node? Right)
    {
        public override string ToString()
        {
            return $"({Value}, {Left}, {Right})";
        }
    }
}