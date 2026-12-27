// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Reflection;

using Conjecture.Internal;

namespace Conjecture.Core.Tests.Internal;

public class CodeConstantsTests
{
    private interface IRule
    {
        bool Allows(int value);
    }

    [Fact]
    public void Numbers_AndTexts_AreFound()
    {
        var constants = ConstantsOf(() => Shipping("", 0, 0, 0));

        Assert.Contains(31_500, constants.Integers.Keys);
        Assert.Contains(7_340_033_000, constants.Integers.Keys);
        Assert.Contains(37.5, constants.Doubles.Keys);
        Assert.Contains(249.95m, constants.Decimals.Keys);
        Assert.Contains("REFUND", constants.Strings.Keys);
    }

    [Fact]
    public void Switch_CoversEveryCase()
    {
        Assert.Superset(new HashSet<Int128> { 400, 401, 402, 403, 404 }, ConstantsOf(() => Describe(1)).Integers.Keys.ToHashSet());
    }

    [Fact]
    public void AsyncMethods_AndInterfaces_AreFollowed()
    {
        Assert.Contains(8_191, ConstantsOf(() => LimitAsync(1)).Integers.Keys);
        Assert.Contains(65_521, ConstantsOf(() => IsAllowed(new Rule(), 1)).Integers.Keys);
    }

    [Fact]
    public void ConstantsOfTheTest_DoNotCount()
    {
        Assert.DoesNotContain(123_457, ConstantsOf(() => Describe(123_457)).Integers.Keys);
    }

    [Fact]
    public void Off_GivesTheSameExamplesAsBefore()
    {
        var parameters = ((Func<int, string, bool>)Compares).Method.GetParameters();
        var without = SharedParameterStrategyResolver.Resolve(parameters, ConjectureData.ForGeneration(new SplittableRandom(5)));
        var data = ConjectureData.ForGeneration(new SplittableRandom(5));

        Assert.Equal(without, SharedParameterStrategyResolver.Resolve(parameters, data));
        Assert.Null(data.Constants);
    }

    private static bool Compares(int x, string text)
    {
        return x == 4096 && text == "REFUND";
    }

    private static CodeConstants ConstantsOf(Delegate test)
    {
        return CodeConstants.Reachable(test.GetMethodInfo());
    }

    private static bool Shipping(string kind, int grams, long id, double temperature)
    {
        return kind == "REFUND" || grams == 31_500 || id == 7_340_033_000 || temperature == 37.5 || Total(249.95m);
    }

    private static bool Total(decimal total)
    {
        return total > 0;
    }

    private static string Describe(int status)
    {
        return status switch
        {
            400 => "a",
            401 => "b",
            402 => "c",
            403 => "d",
            404 => "e",
            _ => "f",
        };
    }

    private static async Task<bool> LimitAsync(int value)
    {
        await Task.Yield();
        return value == 8_191;
    }

    private static bool IsAllowed(IRule rule, int value)
    {
        return rule.Allows(value);
    }

    private sealed class Rule : IRule
    {
        public bool Allows(int value)
        {
            return value != 65_521;
        }
    }
}