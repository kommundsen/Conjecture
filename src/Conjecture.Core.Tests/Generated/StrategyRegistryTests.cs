// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using Conjecture.Generated;
using Conjecture.Internal;

namespace Conjecture.Core.Tests.Generated;

[Collection("Sequential")]
public sealed class StrategyRegistryTests : IDisposable
{
    public void Dispose()
    {
        StrategyRegistry.RegisterParameterResolver(static _ => null);
    }

    [Fact]
    public void ParameterResolver_ReturnsStrategy_IsUsed()
    {
        StrategyRegistry.RegisterParameterResolver(static type => type == typeof(int) ? Strategy.Constant(42) : null);

        Assert.Equal(42, TypeStrategies.For(typeof(int)).GenerateBoxed(NewData()));
    }

    [Fact]
    public void ParameterResolver_DoesNotKnowType_FindsNothing()
    {
        StrategyRegistry.RegisterParameterResolver(static type => type == typeof(int) ? Strategy.Constant(42) : null);

        Assert.Null(StrategyRegistry.FindParameterStrategy(typeof(string)));
    }

    [Fact]
    public void ParameterResolver_KnowsElementType_IsUsedInCollection()
    {
        StrategyRegistry.RegisterParameterResolver(static type => type == typeof(int) ? Strategy.Constant(42) : null);

        var lists = TypeStrategies.For<List<int>>();

        Assert.All(Enumerable.Range(0, 20).SelectMany(_ => lists.Generate(NewData())), value => Assert.Equal(42, value));
    }

    [Fact]
    public void ParameterResolver_StrategyGivesNull_IsNull()
    {
        StrategyRegistry.RegisterParameterResolver(static _ => Strategy.Constant<string?>(null));

        Assert.Null(TypeStrategies.For(typeof(string)).GenerateBoxed(NewData()));
    }

    private static ConjectureData NewData()
    {
        return ConjectureData.ForGeneration(new SplittableRandom(1UL));
    }
}