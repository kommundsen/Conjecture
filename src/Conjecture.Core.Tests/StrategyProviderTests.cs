// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using Conjecture.Internal;

namespace Conjecture.Core.Tests;

public class StrategyProviderTests
{
    private static ConjectureData MakeData(ulong seed = 42UL)
    {
        return ConjectureData.ForGeneration(new SplittableRandom(seed));
    }

    private sealed class PositiveIntsProvider : IStrategyProvider<int>
    {
        public Strategy<int> Create()
        {
            return Strategy.Integers<int>(1, int.MaxValue);
        }
    }

    private sealed class EvenIntsProvider : IStrategyProvider<int>
    {
        public Strategy<int> Create()
        {
            return Strategy.Integers<int>(0, 50).Where(n => n % 2 == 0);
        }
    }

    [Fact]
    public void Create_ReturnsWorkingStrategy()
    {
        IStrategyProvider<int> provider = new PositiveIntsProvider();

        var strategy = provider.Create();

        Assert.NotNull(strategy);
    }

    [Fact]
    public void Create_ReturnedStrategy_GeneratesValuesInRange()
    {
        IStrategyProvider<int> provider = new PositiveIntsProvider();
        var strategy = provider.Create();
        var data = MakeData();

        for (var i = 0; i < 100; i++)
        {
            var value = strategy.Generate(data);
            Assert.True(value >= 1, $"Expected positive value, got {value}");
        }
    }

    [Fact]
    public async Task Strategy_FromProvider_PassesTestRunner()
    {
        IStrategyProvider<int> provider = new PositiveIntsProvider();
        var strategy = provider.Create();
        ConjectureSettings settings = new() { MaxExamples = 50, Seed = 1UL };

        var result = await TestRunner.Run(settings, data =>
        {
            var value = strategy.Generate(data);
            if (value <= 0)
            {
                throw new InvalidOperationException($"Expected positive, got {value}");
            }
        });

        Assert.True(result.Passed);
    }

    [Fact]
    public void Create_ComposedWithWhere_GeneratesOnlyMatchingValues()
    {
        IStrategyProvider<int> provider = new EvenIntsProvider();
        var strategy = provider.Create();
        var data = MakeData();

        for (var i = 0; i < 50; i++)
        {
            var value = strategy.Generate(data);
            Assert.Equal(0, value % 2);
        }
    }
}