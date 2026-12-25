// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using Conjecture;
using Conjecture.Internal;

namespace Conjecture.Core.Tests.Strategies;

public class GenerateRecursiveTests
{
    private static ConjectureData MakeData(ulong seed = 42UL) =>
        ConjectureData.ForGeneration(new SplittableRandom(seed));

    [Fact]
    public void Recursive_WithExplicitMaxDepth_GeneratesValuesInRange()
    {
        var strategy = Strategy.Recursive<int>(
            Strategy.Constant(0),
            self => Strategy.OneOf(Strategy.Constant(0), self.Select(n => n + 1)),
            maxDepth: 3);

        for (ulong seed = 0; seed < 50; seed++)
        {
            var data = MakeData(seed);
            for (var i = 0; i < 20; i++)
            {
                Assert.InRange(strategy.Generate(data), 0, 3);
            }
        }
    }

    [Fact]
    public void Recursive_DefaultMaxDepth_GeneratesValuesUpTo5()
    {
        var strategy = Strategy.Recursive<int>(
            Strategy.Constant(0),
            self => Strategy.OneOf(Strategy.Constant(0), self.Select(n => n + 1)));

        for (ulong seed = 0; seed < 50; seed++)
        {
            var data = MakeData(seed);
            for (var i = 0; i < 20; i++)
            {
                Assert.InRange(strategy.Generate(data), 0, 5);
            }
        }
    }

    [Fact]
    public void Recursive_NullBaseCase_ThrowsArgumentNullException()
    {
        Assert.Throws<ArgumentNullException>(() =>
            Strategy.Recursive<int>(null!, self => self));
    }

    [Fact]
    public void Recursive_NullRecursive_ThrowsArgumentNullException()
    {
        Assert.Throws<ArgumentNullException>(() =>
            Strategy.Recursive<int>(Strategy.Constant(0), null!));
    }

    [Fact]
    public void Recursive_ComposesWithSelect()
    {
        var strategy = Strategy.Recursive<int>(
            Strategy.Constant(0),
            self => Strategy.OneOf(Strategy.Constant(0), self.Select(n => n + 1)),
            maxDepth: 3)
            .Select(n => n.ToString());

        var data = MakeData();
        for (var i = 0; i < 50; i++)
        {
            var result = strategy.Generate(data);
            Assert.True(int.TryParse(result, out _));
        }
    }

    [Fact]
    public void Recursive_ComposesWithWhere()
    {
        var strategy = Strategy.Recursive<int>(
            Strategy.Constant(0),
            self => Strategy.OneOf(Strategy.Constant(0), self.Select(n => n + 1)),
            maxDepth: 3)
            .Where(n => n % 2 == 0);

        var data = MakeData();
        for (var i = 0; i < 50; i++)
        {
            Assert.True(strategy.Generate(data) % 2 == 0);
        }
    }

    [Fact]
    public void Recursive_ComposesWithSelectMany()
    {
        Strategy<(int, int)> strategy = Strategy.Recursive<int>(
            Strategy.Constant(0),
            self => Strategy.OneOf(Strategy.Constant(0), self.Select(n => n + 1)),
            maxDepth: 2)
            .SelectMany(n => Strategy.Constant(n * 10).Select(m => (n, m)));

        var data = MakeData();
        for (var i = 0; i < 50; i++)
        {
            (var n, var m) = strategy.Generate(data);
            Assert.Equal(n * 10, m);
        }
    }

    [Fact]
    public void Recursive_InGenCompose_WorksViaCtxGenerate()
    {
        var recursive = Strategy.Recursive<int>(
            Strategy.Constant(0),
            self => Strategy.OneOf(Strategy.Constant(0), self.Select(n => n + 1)),
            maxDepth: 3);

        var composed = Strategy.Compose(ctx => ctx.Generate(recursive));

        var data = MakeData();
        for (var i = 0; i < 50; i++)
        {
            Assert.InRange(composed.Generate(data), 0, 3);
        }
    }
}