// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using Conjecture;
using Conjecture.Internal;

namespace Conjecture.Core.Tests.Strategies;

public class ConstantStrategyTests
{
    private static ConjectureData MakeData(ulong seed = 42UL) =>
        ConjectureData.ForGeneration(new SplittableRandom(seed));

    [Fact]
    public void Constant_Int_AlwaysReturnsSameValue()
    {
        var strategy = Strategy.Constant(42);
        var data = MakeData();

        for (var i = 0; i < 20; i++)
        {
            Assert.Equal(42, strategy.Generate(data));
        }
    }

    [Fact]
    public void Constant_String_AlwaysReturnsSameValue()
    {
        var strategy = Strategy.Constant("hello");
        var data = MakeData();

        for (var i = 0; i < 20; i++)
        {
            Assert.Equal("hello", strategy.Generate(data));
        }
    }

    [Fact]
    public void Constant_DrawsZeroIRNodes()
    {
        var strategy = Strategy.Constant(42);
        var data = MakeData();

        strategy.Generate(data);

        Assert.Empty(data.IRNodes);
    }

    [Fact]
    public void Constant_WorksWithSelectCombinator()
    {
        var strategy = Strategy.Constant(42).Select(x => x * 2);
        var data = MakeData();

        var result = strategy.Generate(data);

        Assert.Equal(84, result);
    }
}