// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using Conjecture.Internal;

using Xunit;

namespace Conjecture.SelfTests;

public class StrategyLawTests
{
    [PropertyTest]
    public async Task FunctorIdentity_SelectIdentity_ProducesSameValue()
    {
        ConjectureSettings settings = new() { Seed = 0xC0FFEEul, MaxExamples = 1, SaveExamples = false };
        var baseline = 0;
        var mapped = 0;

        await TestRunner.Run(settings, data => baseline = Strategy.Integers<int>().Generate(data));

        await TestRunner.Run(settings, data => mapped = Strategy.Integers<int>().Select(x => x).Generate(data));

        Assert.Equal(baseline, mapped);
    }

    [PropertyTest]
    public async Task FilterTrue_WhereAlwaysTrue_ProducesSameValue()
    {
        ConjectureSettings settings = new() { Seed = 0xDEADBEEFul, MaxExamples = 1, SaveExamples = false };
        var baseline = 0;
        var filtered = 0;

        await TestRunner.Run(settings, data => baseline = Strategy.Integers<int>(0, 1000).Generate(data));

        await TestRunner.Run(settings, data => filtered = Strategy.Integers<int>(0, 1000).Where(_ => true).Generate(data));

        Assert.Equal(baseline, filtered);
    }

    [PropertyTest]
    public async Task FilterFalse_WhereNeverTrue_StopsTheRun()
    {
        // MaxExamples = 1 keeps the test fast; all attempts are filtered so no valid examples run.
        ConjectureSettings settings = new() { Seed = 1ul, MaxExamples = 1, SaveExamples = false };

        await Assert.ThrowsAsync<ConjectureException>(
            () => TestRunner.Run(settings, data => _ = Strategy.Integers<int>().Where(_ => false).Generate(data)));
    }

    [PropertyTest]
    public async Task SelectManyAssociativity_ConstantStrategies_BothSidesEqual()
    {
        ConjectureSettings settings = new() { Seed = 777ul, MaxExamples = 1, SaveExamples = false };

        // s: always 3, f: x -> x*3, g: y -> y+1  →  expected: (3*3)+1 = 10
        var left = 0;
        await TestRunner.Run(settings, data => left = Strategy.Integers<int>(3, 3)
                      .SelectMany(x => Strategy.Integers<int>(x * 3, x * 3))
                      .SelectMany(y => Strategy.Integers<int>(y + 1, y + 1))
                      .Generate(data));

        var right = 0;
        await TestRunner.Run(settings, data => right = Strategy.Integers<int>(3, 3)
                       .SelectMany(x => Strategy.Integers<int>(x * 3, x * 3)
                                           .SelectMany(y => Strategy.Integers<int>(y + 1, y + 1)))
                       .Generate(data));

        Assert.Equal(10, left);
        Assert.Equal(10, right);
    }

    private sealed class ListsOf2To8 : IStrategyProvider<List<int>>
    {
        public Strategy<List<int>> Create()
        {
            return Strategy.Lists(Strategy.Integers<int>(), minSize: 2, maxSize: 8);
        }
    }

    [PropertyTest(MaxExamples = 500)]
    public void ListSizeBoundsRespected([From<ListsOf2To8>] List<int> list)
    {
        Assert.True(list.Count >= 2, $"List size {list.Count} is below minSize 2");
        Assert.True(list.Count <= 8, $"List size {list.Count} exceeds maxSize 8");
    }
}