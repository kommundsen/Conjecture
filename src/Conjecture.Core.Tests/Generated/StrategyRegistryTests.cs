// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using Conjecture.Internal;
using Conjecture.Generated;

namespace Conjecture.Core.Tests.Generated;

[Collection("StrategyRegistry")]
public sealed class StrategyRegistryTests : IDisposable
{
    public void Dispose()
    {
        StrategyRegistry.RegisterParameterResolver(static _ => null);
    }

    [Fact]
    public void TryGenerateParameter_ResolverReturnsStrategy_DrawsFromIt()
    {
        StrategyRegistry.RegisterParameterResolver(static type => type == typeof(int) ? Strategy.Constant(42) : null);

        Assert.True(StrategyRegistry.TryGenerateParameter(typeof(int), NewData(), out var value));
        Assert.Equal(42, value);
    }

    [Fact]
    public void TryGenerateParameter_ResolverDoesNotKnowType_ReturnsFalse()
    {
        StrategyRegistry.RegisterParameterResolver(static type => type == typeof(int) ? Strategy.Constant(42) : null);

        Assert.False(StrategyRegistry.TryGenerateParameter(typeof(string), NewData(), out _));
    }

    [Fact]
    public void TryGenerateParameter_StrategyGivesNull_ReturnsTrue()
    {
        StrategyRegistry.RegisterParameterResolver(static _ => Strategy.Constant<string?>(null));

        Assert.True(StrategyRegistry.TryGenerateParameter(typeof(string), NewData(), out var value));
        Assert.Null(value);
    }

    private static ConjectureData NewData()
    {
        return ConjectureData.ForGeneration(new SplittableRandom(1UL));
    }
}