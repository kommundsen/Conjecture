// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using Conjecture;
using Conjecture.Internal;

namespace Conjecture.Core.Tests.Strategies;

public class TimeSpanStrategyTests
{
    [Theory]
    [InlineData(int.MinValue, int.MaxValue, "value = (00:00:00, 100)")]
    [InlineData(5, 10, "value = (00:00:05, 100)")]
    [InlineData(-10, -5, "value = (-00:00:10, 100)")]
    public async Task TimeSpans_NothingToDoWithTheFailure_ShrinkToTheSimplest(int min, int max, string expected)
    {
        var strategy = Strategy.Tuples(Strategy.TimeSpans(TimeSpan.FromSeconds(min), TimeSpan.FromSeconds(max)), Strategy.Integers<int>());

        var ex = await Assert.ThrowsAsync<PropertyFailedException>(() => Property.ForAll(
            strategy, static pair => pair.Item2 < 100, new() { Seed = 1, SaveExamples = false }, TestContext.Current.CancellationToken));

        Assert.Contains(expected, ex.Message);
    }

    [Fact]
    public void TimeSpans_MinGreaterThanMax_Throws()
    {
        var big = TimeSpan.FromHours(10);
        var small = TimeSpan.FromHours(1);

        Assert.Throws<ArgumentOutOfRangeException>(() => Strategy.TimeSpans(big, small));
    }
}