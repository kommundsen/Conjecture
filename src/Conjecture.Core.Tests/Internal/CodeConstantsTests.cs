// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Numerics;
using System.Text;

using Conjecture.Internal;

namespace Conjecture.Core.Tests.Internal;

public class CodeConstantsTests
{
    private static readonly int Unrelated = Hidden(1);

    private interface IStep
    {
        int Order => 8_675_309;
    }

    private interface IRule
    {
        bool Allows(int value);
    }

    [Fact]
    public void NumbersAndTexts_AreFound()
    {
        var constants = ConstantsOf(() => Shipping("", 0, 0, 0));

        Assert.Contains(31_500, constants.Integers.Keys);
        Assert.Contains(7_340_033_000, constants.Integers.Keys);
        Assert.Contains(37.5, constants.Doubles.Keys);
        Assert.Contains(249.95m, constants.Decimals.Keys);
        Assert.Contains("REFUND", constants.Strings.Keys);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5000)]
    public void DefaultMethodOfAnInterface_AtTheLimitOfMethods_IsNotFollowedForever(int maxMethods)
    {
        Func<int> test = static () => First(new Step());

        var constants = CodeReader.Read(test.Method, maxMethods: maxMethods);

        Assert.Equal(maxMethods > 3, constants.Integers.ContainsKey(8_675_309));
    }

    [Fact]
    public void Dates_AreComputed()
    {
        var constants = ConstantsOf(() => IsSpecial(default, default, default, default));

        Assert.Contains(new DateTime(2024, 2, 29).Ticks, constants.Moments.Keys);
        Assert.Contains(new DateOnly(1999, 12, 31).ToDateTime(default).Ticks, constants.Moments.Keys);
        Assert.Contains(TimeSpan.FromMinutes(45).Ticks, constants.Durations.Keys);
        Assert.Contains(new TimeOnly(17, 30).Ticks, constants.TimesOfDay.Keys);
        Assert.DoesNotContain(2024, constants.Integers.Keys);
    }

    [Fact]
    public void Switch_CoversEveryCase()
    {
        Assert.Superset(new HashSet<long> { 400, 401, 402, 403, 404 }, ConstantsOf(() => Describe(1)).Integers.Keys.ToHashSet());
    }

    [Fact]
    public void SwitchOnTexts_FindsTextsAndNotTheirHashCodes()
    {
        var constants = ConstantsOf(() => Price("a"));

        Assert.Superset(new HashSet<string> { "apple", "grape", "lemon", "mango", "peach", "melon", "berry" }, constants.Strings.Keys.ToHashSet());
        Assert.DoesNotContain(constants.Integers.Keys, number => Math.Abs(number) > 1000);
    }

    [Fact]
    public void AsyncMethodsAndInterfacesAndGenericCalls_AreFollowed()
    {
        Assert.Contains(8_191, ConstantsOf(() => LimitAsync(1)).Integers.Keys);
        Assert.Contains(65_521, ConstantsOf(() => IsAllowed(new Rule(), 1)).Integers.Keys);
        Assert.Contains(77_003, ConstantsOf(() => Activator.CreateInstance<Service>()).Integers.Keys);
    }

    [Fact]
    public void Depth_IsTheNumberOfCalls()
    {
        var constants = ConstantsOf(() => Outer(1));

        Assert.Equal(1, constants.Integers[5_001]);
        Assert.Equal(2, constants.Integers[5_002]);
    }

    [Fact]
    public void ConstantsOfTheTestAndItsClass_DoNotCount()
    {
        var constants = ConstantsOf(() =>
        {
            Func<int, bool> inner = x => x == 123_458;
            return Describe(123_457) == "" || inner(Unrelated);
        });

        Assert.DoesNotContain(123_457, constants.Integers.Keys);
        Assert.DoesNotContain(123_458, constants.Integers.Keys);
        Assert.DoesNotContain(99_991, constants.Integers.Keys);
    }

    [Fact]
    public void ConstantsForMessages_DoNotCount()
    {
        var constants = ConstantsOf(() => Fail(1));

        Assert.DoesNotContain("Too large.", constants.Strings.Keys);
        Assert.DoesNotContain("The value is ", constants.Strings.Keys);
        Assert.Contains(6_007, constants.Integers.Keys);
    }

    [Fact]
    public async Task ForAll_FindsConstants()
    {
        await AssertFinds(Strategy.Integers<int>(), x => IsNot(x, 40_961));
        await AssertFinds(Strategy.Integers(10_000u, 4_000_000_000u), x => x != Large());
        await AssertFinds(Strategy.Integers(-BigInteger.Pow(10, 30), BigInteger.Pow(10, 30)), x => IsNot(x, 40_961));
        await AssertFinds(Strategy.Doubles(), x => !IsFever(x));
        await AssertFinds(Strategy.Decimals(), x => !IsLimit(x));
        await AssertFinds(Strategy.Decimals(0m, 1000m), x => !IsLimit(x));
        await AssertFinds(Strategy.Strings(), x => !IsRefund(x));
        await AssertFinds(Strategy.Chars(), x => !IsEuro(x));
        await AssertFinds(Strategy.Runes(), x => !IsEuro((char)x.Value));
        await AssertFinds(Strategy.DateTimes(), x => !IsSpecial(x, default, default, default));
        await AssertFinds(Strategy.DateOnlys(), x => !IsSpecial(default, x, default, default));
        await AssertFinds(Strategy.TimeSpans(), x => !IsSpecial(default, default, x, default));
        await AssertFinds(Strategy.TimeOnlys(), x => !IsSpecial(default, default, default, x));
    }

    [Fact]
    public async Task ForAll_WithoutCodeConstants_DoesNotFindThem()
    {
        await Property.ForAll(
            Strategy.Integers<int>(), x => !IsSerial(x), new() { Seed = 1, UseCodeConstants = false }, TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task Explanation_KnowsAConstantThatPasses()
    {
        ConjectureSettings settings = new() { Seed = 1, SaveExamples = false };

        var failure = await Assert.ThrowsAsync<PropertyFailedException>(
            () => Property.ForAll(Strategy.Integers<int>(), IsSerial, settings, TestContext.Current.CancellationToken));

        Assert.Contains("every value tried fails, except 123456789", failure.Message);
    }

    [Fact]
    public void EveryRange_HasTheConstantsInside()
    {
        AssertMakes(Strategy.Integers(-50_000, -10), -4_321, -4_320, -4_322);
        AssertMakes(Strategy.Integers(-50_000, 50_000), -4_321, 9_876);
        AssertMakes(Strategy.Integers(5_000, 50_000), 9_876, 9_877);
        AssertMakes(Strategy.Integers<short>(), (short)-4_321, (short)9_876);
        AssertMakes(Strategy.Integers<UInt128>(), (UInt128)9_876, ulong.MaxValue - 4_320);
        AssertMakes(Strategy.Integers<Int128>(), -4_321, 9_876);
        AssertMakes(Strategy.Integers(new BigInteger(-50_000), new BigInteger(-10)), new BigInteger(-4_321));
        AssertMakes(Strategy.Integers(new BigInteger(5_000), new BigInteger(50_000)), new BigInteger(9_876));
        AssertMakes(Strategy.Decimals(-50_000m, -1m), -4_321m, -12.75m);
        AssertMakes(Strategy.Decimals(-50_000m, 50_000m), -4_321m, 9_876m, -12.75m);
        AssertMakes(Strategy.Decimals(5_000.5m, 50_000m), 9_876m);
        AssertMakes(Strategy.Doubles(5_000, 50_000), 9_876);
        AssertMakes(Strategy.Floats(), -4_321f, 9_876f);
    }

    [Fact]
    public void AnotherConstant_KeepsTheOtherValuesOfASeed()
    {
        CodeConstants before = new();
        CodeConstants after = new();
        for (var i = 1; i <= 20; i++)
        {
            before.Integers.Add(i * 1_000_000, 1);
            after.Integers.Add(i == 7 ? 7_777_777 : i * 1_000_000, 1);
        }

        var strategy = Strategy.Integers<int>();
        var changed = 0;
        for (var seed = 0UL; seed < 2000; seed++)
        {
            var old = strategy.Generate(ConjectureData.ForGeneration(new SplittableRandom(seed), before));
            var now = strategy.Generate(ConjectureData.ForGeneration(new SplittableRandom(seed), after));
            if (old != now)
            {
                changed++;
                Assert.True(Math.Abs(old - 7_000_000) <= 1 || Math.Abs(now - 7_777_777) <= 1, $"{old} became {now}");
            }
        }

        Assert.InRange(changed, 1, 60);
    }

    private static async Task AssertFinds<T>(Strategy<T> strategy, Func<T, bool> assertion)
    {
        ConjectureSettings settings = new() { Seed = 3, MaxExamples = 1000, ExplainFailures = false };
        await Assert.ThrowsAsync<PropertyFailedException>(() => Property.ForAll(strategy, assertion, settings, TestContext.Current.CancellationToken));
    }

    private static void AssertMakes<T>(Strategy<T> strategy, params T[] expected)
    {
        CodeConstants constants = new();
        constants.Integers.Add(-4_321, 1);
        constants.Integers.Add(9_876, 1);
        constants.Decimals.Add(-12.75m, 1);
        var values = Enumerable.Range(0, 1000)
            .Select(seed => strategy.Generate(ConjectureData.ForGeneration(new SplittableRandom((ulong)seed), constants))).ToHashSet();

        Assert.All(expected, value => Assert.Contains(value, values));
    }

    private static int First(IStep step)
    {
        return step.Order;
    }

    private static CodeConstants ConstantsOf(Delegate test)
    {
        return CodeReader.Read(test.Method);
    }

    private static int Hidden(int value)
    {
        return value == 99_991 ? 1 : 2;
    }

    private static bool IsNot(BigInteger value, int other)
    {
        return value != other || other != Limit();
    }

    private static int Limit()
    {
        return 40_961;
    }

    private static uint Large()
    {
        return 3_123_456_789;
    }

    private static bool IsSerial(int value)
    {
        return value == 123_456_789;
    }

    private static bool IsFever(double value)
    {
        return value == 37.5;
    }

    private static bool IsLimit(decimal value)
    {
        return value == 249.95m;
    }

    private static bool IsRefund(string value)
    {
        return value == "REFUND";
    }

    private static bool IsEuro(char value)
    {
        return value == '\u20AC';
    }

    private static bool IsSpecial(DateTime moment, DateOnly day, TimeSpan duration, TimeOnly time)
    {
        return moment == new DateTime(2024, 2, 29)
            || day == new DateOnly(1999, 12, 31)
            || duration == TimeSpan.FromMinutes(45)
            || time == new TimeOnly(17, 30);
    }

    private static bool Shipping(string kind, int grams, long id, double temperature)
    {
        return kind == "REFUND" || grams == 31_500 || id == 7_340_033_000 || temperature == 37.5 || IsLimit(1m);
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

    private static int Price(string fruit)
    {
        return fruit switch
        {
            "apple" => 3,
            "grape" => 4,
            "lemon" => 5,
            "mango" => 6,
            "peach" => 7,
            "melon" => 8,
            "berry" => 9,
            _ => 10,
        };
    }

    private static int Outer(int value)
    {
        return value == 5_001 ? 0 : Inner(value);
    }

    private static int Inner(int value)
    {
        return value == 5_002 ? 0 : 1;
    }

    private static string Fail(int value)
    {
        return value > 6_007 ? throw new InvalidOperationException("Too large.") : $"The value is {value}";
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

    private sealed class Service
    {
        public Service()
        {
            Number = Environment.TickCount == 77_003 ? 1 : 2;
        }

        public int Number { get; }
    }

    private sealed class Step : IStep;
}