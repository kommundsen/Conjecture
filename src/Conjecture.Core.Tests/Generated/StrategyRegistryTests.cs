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
    public void GenerateParameter_ResolverReturnsStrategy_DrawsFromIt()
    {
        StrategyRegistry.RegisterParameterResolver(static type => type == typeof(int) ? Strategy.Constant(42) : null);

        Assert.Equal(42, StrategyRegistry.GenerateParameter(typeof(int), NewData()));
    }

    [Fact]
    public void GenerateParameter_ResolverDoesNotKnowType_ReturnsNull()
    {
        StrategyRegistry.RegisterParameterResolver(static type => type == typeof(int) ? Strategy.Constant(42) : null);

        Assert.Null(StrategyRegistry.GenerateParameter(typeof(string), NewData()));
    }

    private static ConjectureData NewData()
    {
        return ConjectureData.ForGeneration(new SplittableRandom(1UL));
    }
}
