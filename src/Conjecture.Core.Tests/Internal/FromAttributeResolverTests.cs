// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Reflection;

using Conjecture.Internal;

namespace Conjecture.Core.Tests.Internal;

public class FromAttributeResolverTests
{
    private sealed class PositiveIntsProvider : IStrategyProvider<int>
    {
        public Strategy<int> Create()
        {
            return Strategy.Integers<int>(1, int.MaxValue);
        }
    }

#pragma warning disable IDE0060
    private static void FromPositiveInts([From<PositiveIntsProvider>] int n) { }
#pragma warning restore IDE0060

    [Theory]
    [InlineData(nameof(FromPositiveInts))]
    [InlineData(nameof(FromPositiveIntsMethod))]
    public async Task FailingProperty_ReportsTheSmallestValue(string methodName)
    {
        var parameters = GetParameters(methodName);

        var result = await TestRunner.Run(
            new() { MaxExamples = 200, Seed = 1UL },
            data => Assert.True((int)SharedParameterStrategyResolver.Resolve(parameters, data)[0] < 5));

        Assert.False(result.Passed);
        Assert.Contains("n = 5", TestCaseHelper.BuildFailureMessage(result, parameters));
    }

    [Theory]
    [InlineData(nameof(FromEvenInts))]
    [InlineData(nameof(FromEvenIntsMethod))]
    public async Task StrategyRejectsTheExample_IsNotAFailure(string methodName)
    {
        var parameters = GetParameters(methodName);

        var result = await TestRunner.Run(
            new() { MaxExamples = 20, Seed = 1UL },
            data => SharedParameterStrategyResolver.Resolve(parameters, data));

        Assert.True(result.Passed);
    }

    private static ParameterInfo[] GetParameters(string methodName)
    {
        return typeof(FromAttributeResolverTests)
            .GetMethod(methodName, BindingFlags.NonPublic | BindingFlags.Static)!
            .GetParameters();
    }

#pragma warning disable IDE0060
    private static void FromPositiveIntsMethod([FromMethod(nameof(PositiveInts))] int n) { }
    private static void FromEvenInts([From<EvenIntsProvider>] int n) { }
    private static void FromEvenIntsMethod([FromMethod(nameof(EvenInts))] int n) { }
#pragma warning restore IDE0060

    private static Strategy<int> PositiveInts()
    {
        return Strategy.Integers<int>(1, int.MaxValue);
    }

    // Rejects about half of the examples.
    private static Strategy<int> EvenInts()
    {
        return Strategy.Integers<int>(0, 100).SelectMany(static n => Strategy.Constant(n).Where(static x => x % 2 == 0));
    }

    private sealed class EvenIntsProvider : IStrategyProvider<int>
    {
        public Strategy<int> Create()
        {
            return EvenInts();
        }
    }
}