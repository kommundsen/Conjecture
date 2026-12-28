// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using Conjecture.Internal;

namespace Conjecture.Core.Tests.Internal;

public sealed class GrowthReportTests
{
    [Fact]
    public void Format_LastRowsShowMoreThanTheMeasuredPower_SaysWhatTheyShow()
    {
        GrowthResult<int> result = new(new("random items", static size => size), 1.54, false, [(1_000, 1e6), (4_000, 5e6), (16_000, 80e6)]);

        var message = GrowthReport.Format(result, Growth.Linear, seed: 1);

        Assert.StartsWith("The time grows too fast: about quadratic, ", message);
        Assert.Contains("Twice as many items take about 4.0 times as long.", message);
    }

    // The rows of a quadratic method whose largest input no longer fits in the cache.
    [Fact]
    public void Format_LastRowIsSlowerThanTheMeasuredPower_NamesTheMeasuredGrowth()
    {
        GrowthResult<int> result = new(new("random items", static size => size), 2.1, false, [(1_246, 1.026e6), (6_970, 121.44e6)]);

        var message = GrowthReport.Format(result, Growth.Linear, seed: 1);

        Assert.StartsWith("The time grows too fast: about quadratic, ", message);
        Assert.Contains("Twice as many items take about 6.8 times as long.", message);
    }

    // The times of single runs can be off, but the measured power is above the limit.
    [Fact]
    public void Format_LastRowsShowNoGrowth_SaysTheMeasuredPower()
    {
        GrowthResult<int> result = new(new("random items", static size => size), 2, false, [(1_000, 1e6), (4_000, 4e6)]);

        Assert.Contains("Twice as many items take about 4.0 times as long.", GrowthReport.Format(result, Growth.Linear, seed: 1));
    }
}