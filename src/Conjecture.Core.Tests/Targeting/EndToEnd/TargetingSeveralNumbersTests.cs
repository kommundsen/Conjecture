// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

namespace Conjecture.Core.Tests.Targeting.EndToEnd;

public class TargetingSeveralNumbersTests
{
    private const int Runs = 40;

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(5)]
    public async Task Maximize_MovesEveryNumberToThePeak(int count)
    {
        // Random examples alone almost never get this close to the peak with two numbers or more.
        int[] peak = [7300, 4100, 9050, 120, 6666];
        var strategy = Strategy.Lists(Strategy.Integers(0, 10_000), count, count);

        var found = await CountRunsThatFail(strategy, numbers =>
        {
            var distance = numbers.Zip(peak, static (number, best) => (double)Math.Abs(number - best)).Sum();
            Property.Maximize(-distance);
            return distance > 5;
        });

        Assert.Equal(Runs, found);
    }

    [Fact]
    public async Task Minimize_MovesEveryNumberToTheLowestPoint()
    {
        var strategy = Strategy.Tuples(Strategy.Doubles(-1000, 1000), Strategy.Doubles(-1000, 1000));

        var found = await CountRunsThatFail(strategy, point =>
        {
            var height = Math.Pow(point.Item1 - 312.5, 2) + Math.Pow(point.Item2 + 77.25, 2);
            Property.Minimize(height);
            return height > 0.01;
        });

        Assert.Equal(Runs, found);
    }

    [Fact]
    public async Task Maximize_WithSeveralLabels_MovesTheNumbersOfEachLabel()
    {
        var number = Strategy.Integers(0, 10_000);

        var found = await CountRunsThatFail(Strategy.Tuples(number, number), pair =>
        {
            Property.Maximize(-Math.Abs(pair.Item1 - 7300), "first");
            Property.Maximize(-Math.Abs(pair.Item2 - 4100), "second");
            return pair.Item2 != 4100;
        });

        Assert.Equal(Runs, found);
    }

    private static async Task<int> CountRunsThatFail<T>(Strategy<T> strategy, Func<T, bool> property)
    {
        var failures = 0;
        for (var seed = 1UL; seed <= Runs; seed++)
        {
            try
            {
                await Property.ForAll(strategy, property, new() { MaxExamples = 1000, Seed = seed, ExplainFailures = false, UseCodeConstants = false });
            }
            catch (PropertyFailedException)
            {
                failures++;
            }
        }

        return failures;
    }
}
