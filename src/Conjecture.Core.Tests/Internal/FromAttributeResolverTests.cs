// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Reflection;

using Conjecture.Core;
using Conjecture.Core.Internal;

using Xunit;

namespace Conjecture.Core.Tests.Internal;

public class FromAttributeResolverTests
{
    private sealed class PositiveIntsProvider : IStrategyProvider<int>
    {
        public Strategy<int> Create() => Strategy.Integers<int>(1, int.MaxValue);
    }

    private sealed class StringProvider : IStrategyProvider<string>
    {
        public Strategy<string> Create() => Strategy.Strings();
    }

    private static ConjectureData MakeData(ulong seed = 42UL) =>
        ConjectureData.ForGeneration(new SplittableRandom(seed));

#pragma warning disable IDE0060
    private static void FromPositiveInts([From<PositiveIntsProvider>] int n) { }
    private static void MixedParams([From<PositiveIntsProvider>] int n, string s) { }
    private static void WrongType([From<StringProvider>] int n) { }
    private static void PlainInt(int n) { }
#pragma warning restore IDE0060

    private static ParameterInfo[] ParamsOf(string methodName) =>
        typeof(FromAttributeResolverTests)
            .GetMethod(methodName, BindingFlags.NonPublic | BindingFlags.Static)!
            .GetParameters();

    [Fact]
    public void Resolve_FromAttribute_UsesProviderStrategy()
    {
        var parameters = ParamsOf(nameof(FromPositiveInts));

        for (var i = 0; i < 50; i++)
        {
            var args = SharedParameterStrategyResolver.Resolve(parameters, MakeData((ulong)i));
            var value = Assert.IsType<int>(args[0]);
            Assert.True(value >= 1, $"Expected positive int from provider, got {value}");
        }
    }

    [Fact]
    public void Resolve_FromAttribute_InstantiatesProviderAndDrawsValue()
    {
        var parameters = ParamsOf(nameof(FromPositiveInts));
        var args = SharedParameterStrategyResolver.Resolve(parameters, MakeData());

        Assert.Single(args);
        Assert.IsType<int>(args[0]);
    }

    [Fact]
    public void Resolve_TypeMismatch_ThrowsInvalidOperationException()
    {
        var parameters = ParamsOf(nameof(WrongType));

        var ex = Assert.Throws<InvalidOperationException>(
            () => SharedParameterStrategyResolver.Resolve(parameters, MakeData()));

        Assert.Contains("string", ex.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("int", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Resolve_NoFromAttribute_FallsBackToTypeInference()
    {
        var parameters = ParamsOf(nameof(PlainInt));
        var args = SharedParameterStrategyResolver.Resolve(parameters, MakeData());

        Assert.Single(args);
        Assert.IsType<int>(args[0]);
    }

    [Fact]
    public void Resolve_MixedParams_FromAndInferred_BothResolved()
    {
        var parameters = ParamsOf(nameof(MixedParams));
        var args = SharedParameterStrategyResolver.Resolve(parameters, MakeData());

        Assert.Equal(2, args.Length);
        var n = Assert.IsType<int>(args[0]);
        Assert.IsType<string>(args[1]);
        Assert.True(n >= 1, $"Expected positive int from [From<>], got {n}");
    }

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

    private static void FromPositiveIntsMethod([FromMethod(nameof(PositiveInts))] int n) { }
    private static void FromEvenInts([From<EvenIntsProvider>] int n) { }
    private static void FromEvenIntsMethod([FromMethod(nameof(EvenInts))] int n) { }

    private static Strategy<int> PositiveInts()
    {
        return Strategy.Integers<int>(1, int.MaxValue);
    }

    // Rejects about half of the examples.
    private static Strategy<int> EvenInts()
    {
        return Strategy.Integers<int>(0, 100).SelectMany(static n => Strategy.Just(n).Where(static x => x % 2 == 0));
    }

    private sealed class EvenIntsProvider : IStrategyProvider<int>
    {
        public Strategy<int> Create()
        {
            return EvenInts();
        }
    }
}
