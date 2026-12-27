// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using Conjecture.Internal;

using Microsoft.Extensions.Logging;

namespace Conjecture.Core.Tests.Internal;

public class ExampleTallyTests
{
    [Fact]
    public async Task RareLabel_FailsTheTest()
    {
        var failure = await Assert.ThrowsAsync<ConjectureException>(() => RunWithShare(2));

        Assert.Contains("had \"rare\", but the test asks for at least 10%", failure.Message);
    }

    [Fact]
    public async Task CommonLabel_RunsNoExtraExamples()
    {
        Assert.Equal(100, await RunWithShare(40));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public async Task LabelAboveTheLimit_NeverFails(ulong seed)
    {
        Assert.True(await RunWithShare(12, seed) >= 100);
    }

    [Fact]
    public async Task ShowTested_LogsEachArgument()
    {
        List<string> lines = [];
        await TestRunner.Run(
            new() { Seed = 1, SaveExamples = false, ShowTested = true, TestParameters = ["flag"], Logger = new TestOutputLogger(lines.Add, LogLevel.Information) },
            data => SharedParameterStrategyResolver.Resolve(((Action<bool>)(static flag => { })).Method.GetParameters(), data));

        Assert.Contains(lines, line => line.Contains("Tested 100 examples.") && line.Contains("  flag: false "));
    }

    private static async Task<int> RunWithShare(int percent, ulong seed = 1)
    {
        var count = 0;
        SplittableRandom random = new(seed);
        await TestRunner.Run(new() { Seed = seed, SaveExamples = false }, _ =>
        {
            count++;
            Property.Label("rare", random.Below(100) < percent, atLeast: 0.1);
        });
        return count;
    }
}