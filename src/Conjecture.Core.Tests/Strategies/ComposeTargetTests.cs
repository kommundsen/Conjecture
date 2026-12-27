// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using Conjecture;
using Conjecture.Internal;

namespace Conjecture.Core.Tests.Strategies;

public class ComposeTargetTests
{
    [Fact]
    public async Task Compose_Maximize_RecordsObservation()
    {
        var strategy = Strategy.Compose(ctx =>
        {
            var n = ctx.Generate(Strategy.Integers<int>(0, 100));
            ctx.Maximize(n, "size");
            return n;
        });

        ConjectureSettings settings = new() { MaxExamples = 1, Seed = 1UL };
        var result = await TestRunner.Run(settings, data =>
        {
            var value = strategy.Generate(data);
            Assert.True(data.Observations.ContainsKey("size"));
            Assert.Equal((double)value, data.Observations["size"]);
        });

        Assert.True(result.Passed);
    }

    [Fact]
    public async Task Compose_Minimize_RecordsNegatedObservation()
    {
        var strategy = Strategy.Compose(ctx =>
        {
            var n = ctx.Generate(Strategy.Integers<int>(1, 100));
            ctx.Minimize(n, "size");
            return n;
        });

        ConjectureSettings settings = new() { MaxExamples = 1, Seed = 1UL };
        var result = await TestRunner.Run(settings, data =>
        {
            var value = strategy.Generate(data);
            Assert.Equal(-(double)value, data.Observations["size"]);
        });

        Assert.True(result.Passed);
    }

    [Fact]
    public async Task Compose_Maximize_DefaultLabel()
    {
        var strategy = Strategy.Compose(ctx =>
        {
            var n = ctx.Generate(Strategy.Integers<int>(0, 100));
            ctx.Maximize(n);
            return n;
        });

        ConjectureSettings settings = new() { MaxExamples = 1, Seed = 1UL };
        var result = await TestRunner.Run(settings, data =>
        {
            strategy.Generate(data);
            Assert.True(data.Observations.ContainsKey("default"));
        });

        Assert.True(result.Passed);
    }

    [Fact]
    public async Task Compose_Maximize_NaN_Throws()
    {
        var strategy = Strategy.Compose(ctx =>
        {
            Assert.Throws<ArgumentException>(() => ctx.Maximize(double.NaN));
            return 0;
        });

        ConjectureSettings settings = new() { MaxExamples = 1, Seed = 1UL };
        var result = await TestRunner.Run(settings, data => strategy.Generate(data));

        Assert.True(result.Passed);
    }
}