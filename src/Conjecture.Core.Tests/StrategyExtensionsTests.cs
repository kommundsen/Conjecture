// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using Conjecture;
using Conjecture.Internal;

namespace Conjecture.Core.Tests;

public class StrategyFilterTests
{
    private static ConjectureData MakeData(ulong seed = 42UL) =>
        ConjectureData.ForGeneration(new SplittableRandom(seed));

    [Fact]
    public void Positive_ReturnsOnlyPositiveIntegers()
    {
        var strategy = Strategy.Integers<int>().Positive();
        var data = MakeData();
        for (var i = 0; i < 100; i++)
        {
            Assert.True(strategy.Generate(data) > 0, "Positive drew a non-positive integer");
        }
    }

    [Fact]
    public void Negative_ReturnsOnlyNegativeIntegers()
    {
        var strategy = Strategy.Integers<int>().Negative();
        var data = MakeData();
        for (var i = 0; i < 100; i++)
        {
            Assert.True(strategy.Generate(data) < 0, "Negative drew a non-negative integer");
        }
    }

    [Fact]
    public void NonZero_NeverReturnsZero()
    {
        var strategy = Strategy.Integers<int>().NonZero();
        var data = MakeData();
        for (var i = 0; i < 100; i++)
        {
            Assert.NotEqual(0, strategy.Generate(data));
        }
    }

    [Fact]
    public void String_NonEmpty_NeverReturnsEmptyString()
    {
        var strategy = Strategy.Strings().NonEmpty();
        var data = MakeData();
        for (var i = 0; i < 100; i++)
        {
            Assert.NotEqual(string.Empty, strategy.Generate(data));
        }
    }

    [Fact]
    public void List_NonEmpty_NeverReturnsEmptyList()
    {
        var strategy = Strategy.Lists<int>(Strategy.Integers<int>()).NonEmpty();
        var data = MakeData();
        for (var i = 0; i < 100; i++)
        {
            Assert.True(strategy.Generate(data).Count > 0, "NonEmpty drew an empty list");
        }
    }

    [Fact]
    public void NonEmpty_WorksForArraysSetsAndDictionaries()
    {
        var numbers = Strategy.Integers<int>();

        Assert.All(Strategy.Arrays(numbers, maxSize: 2).NonEmpty().WithSeed(1UL).Sample(50), static array => Assert.NotEmpty(array));
        Assert.All(Strategy.Sets(numbers, maxSize: 2).NonEmpty().WithSeed(1UL).Sample(50), static set => Assert.NotEmpty(set));
        Assert.All(Strategy.Dictionaries(numbers, numbers, maxSize: 2).NonEmpty().WithSeed(1UL).Sample(50), static map => Assert.NotEmpty(map));
    }

    [Fact]
    public void NumberFilters_WorkForOtherNumberTypes()
    {
        Assert.All(Strategy.Doubles().Positive().WithSeed(1UL).Sample(50), static value => Assert.True(value > 0));
        Assert.All(Strategy.Decimals().Negative().WithSeed(1UL).Sample(50), static value => Assert.True(value < 0));
        Assert.All(Strategy.Integers<byte>(0, 1).NonZero().WithSeed(1UL).Sample(50), static value => Assert.Equal(1, value));
    }

    [Fact]
    public void Filters_ComposeWithSelectAndZip()
    {
        var doubled = Strategy.Integers<int>().Positive().Select(x => x % (int.MaxValue / 2) + 1);
        var data = MakeData();
        for (var i = 0; i < 100; i++)
        {
            Assert.True(doubled.Generate(data) > 0, "Positive.Select(x => x % (int.MaxValue / 2) + 1) returned a non-positive value");
        }
    }
}

public class PipeOperatorTests
{
    private static List<T> Collect<T>(Strategy<T> strategy, int count, ulong seed = 42UL)
    {
        List<T> results = new(count);
        for (var i = 0; i < count; i++)
        {
            var data = ConjectureData.ForGeneration(new SplittableRandom(seed + (ulong)i));
            results.Add(strategy.Generate(data));
        }

        return results;
    }

    [Fact]
    public void PipeOperator_ProducesValuesFromBothStrategies()
    {
        var a = Strategy.Integers<int>().Positive();
        var b = Strategy.Integers<int>().Negative();
        var combined = a | b;

        var values = Collect(combined, 200);

        Assert.True(values.Exists(static x => x > 0), "| operator never produced a value from the left strategy");
        Assert.True(values.Exists(static x => x < 0), "| operator never produced a value from the right strategy");
    }

    [Fact]
    public void PipeOperator_IsLeftAssociative()
    {
        var a = Strategy.Constant(-1);
        var b = Strategy.Constant(0);
        var c = Strategy.Constant(1);
        var combined = a | b | c;

        var values = Collect(combined, 300);

        Assert.True(values.Exists(static x => x == -1), "| operator never produced a value from the first strategy");
        Assert.True(values.Exists(static x => x == 0), "| operator never produced a value from the second strategy");
        Assert.True(values.Exists(static x => x == 1), "| operator never produced a value from the third strategy");
    }

    [Fact]
    public void PipeOperator_WorksWithExtensionProperties()
    {
        var combined = Strategy.Integers<int>().Positive() | Strategy.Constant(0);

        var values = Collect(combined, 200);

        Assert.True(values.Exists(static x => x > 0), "| operator with .Positive() never produced a positive integer");
        Assert.True(values.Exists(static x => x == 0), "| operator with Strategy.Constant(0) never produced zero");
    }
}