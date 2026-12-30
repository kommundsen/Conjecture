// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Collections;
using System.Collections.Immutable;
using System.Reflection;

using Conjecture.Internal;

namespace Conjecture.Core.Tests.Internal;

public class SharedParameterStrategyResolverTests
{
    private sealed class PositiveIntsProvider : IStrategyProvider<int>
    {
        public Strategy<int> Create()
        {
            return Strategy.Integers<int>(1, int.MaxValue);
        }
    }

    private sealed class StringProvider : IStrategyProvider<string>
    {
        public Strategy<string> Create()
        {
            return Strategy.Strings();
        }
    }

    private sealed class BrokenProvider : IStrategyProvider<int>
    {
        public Strategy<int> Create()
        {
            return Strategy.Integers(2, 1);
        }
    }

    private static ConjectureData MakeData(ulong seed = 42UL)
    {
        return ConjectureData.ForGeneration(new SplittableRandom(seed));
    }

    // ─── Factory methods used as [FromMethod] targets ───────────────────────

    public static Strategy<int> EvenInts()
    {
        return Strategy.Integers<int>(0, 25).Select(n => n * 2);
    }

    public Strategy<int> NonStaticFactory()
    {
        return Strategy.Integers<int>();
    }

    public static string WrongReturnTypeFactory()
    {
        return "not a strategy";
    }

    // ─── Helper stubs for ParameterInfo extraction ───────────────────────────

#pragma warning disable IDE0060
    private static void IntParamMethod(int n) { }
    private static void Ranges(
        [StrategyRange(-3, 3)] int number,
        [StrategyRange(200, 255)] byte small,
        [StrategyRange(1.0, 2.0)] long whole,
        [StrategyRange(0.1, 0.3)] decimal money,
        [StrategyRange(0.1, 0.3)] double real,
        [StrategyRange(1, 2)] float single,
        [StrategyRange(1, 2)] int? nullable,
        [StrategyRange("2026-01-01", "2026-01-31")] DateOnly day)
    { }
    private static void Texts([StrategyStringLength(2, 4)] string length, [StrategyRegex("^[ab]{3}$")] string pattern) { }
    private static void FullRegex([StrategyRegex(@"^\d$", UnicodeCoverage = UnicodeCoverage.Full)] string s) { }
    private static void FromBroken([From<BrokenProvider>] int n) { }
    private static void RangeOnString([StrategyRange(1, 2)] string s) { }
    private static void RangeOnEnum([StrategyRange(1, 2)] DayOfWeek day) { }
    private static void LengthOnInt([StrategyStringLength(1, 2)] int n) { }
    private static void Sizes(
        [StrategySize(2, 4)] int[] array,
        [StrategySize(2, 4)] IReadOnlyList<string> list,
        [StrategySize(2, 4)] HashSet<int> set,
        [StrategySize(2, 4)] Dictionary<int, List<int>> dictionary,
        [StrategySize(2, 4)] ImmutableArray<int> immutable)
    { }
    private static void SizeOnString([StrategySize(1, 2)] string s) { }
    private static void SizeAndLength([StrategySize(1, 2), StrategyStringLength(1, 5)] string s) { }
    private static void WrongSize([StrategySize(3, 2)] int[] xs) { }
    private static void RegexOnInt([StrategyRegex("a")] int n) { }
    private static void TwoLimits([StrategyRegex("a+"), StrategyStringLength(1, 5)] string n) { }
    private static void BoolParamMethod(bool b) { }
    private static void StringParamMethod(string s) { }
    private static void FloatParamMethod(float f) { }
    private static void DoubleParamMethod(double d) { }
    private static void ListIntParamMethod(List<int> xs) { }
    private static void DayOfWeekParamMethod(DayOfWeek day) { }
    private static void NullableIntParamMethod(int? x) { }
    private static void TimeProviderParamMethod(TimeProvider g) { }

    private static void FromPositiveInts([From<PositiveIntsProvider>] int n) { }
    private static void WrongProviderType([From<StringProvider>] int n) { }
    private static void MixedParams([From<PositiveIntsProvider>] int n, string s) { }

    private static void WithEvenInts([FromMethod(nameof(EvenInts))] int n) { }
    private static void WithMissingMethod([FromMethod("NoSuchMethod")] int n) { }
    private static void WithNonStaticFactory([FromMethod(nameof(NonStaticFactory))] int n) { }
    private static void WithWrongReturnType([FromMethod(nameof(WrongReturnTypeFactory))] int n) { }
    private sealed class NullProvider : IStrategyProvider<string>
    {
        public Strategy<string> Create()
        {
            return Strategy.Constant<string>(null!);
        }
    }

    public sealed class Registered;

    [GenerateStrategy]
    public sealed class RegisteredStrategyProvider : IStrategyProvider<Registered>
    {
        public Strategy<Registered> Create()
        {
            return Strategy.Constant<Registered>(null!);
        }
    }

    public static Strategy<string> NullStrings()
    {
        return Strategy.Constant<string>(null!);
    }

    private static void NullFromAttribute([From<NullProvider>] string s) { }
    private static void NullFromMethod([FromMethod(nameof(NullStrings))] string s) { }
    private static void NullFromRegisteredProvider(Registered r) { }
#pragma warning restore IDE0060

    [Theory]
    [InlineData(nameof(NullFromAttribute))]
    [InlineData(nameof(NullFromMethod))]
    [InlineData(nameof(NullFromRegisteredProvider))]
    public void Resolve_StrategyGivesNull_PassesNull(string methodName)
    {
        var args = SharedParameterStrategyResolver.Resolve(ParamsOf(methodName), MakeData());

        Assert.Null(Assert.Single(args));
    }

    private static ParameterInfo[] ParamsOf(string methodName)
    {
        return typeof(SharedParameterStrategyResolverTests)
            .GetMethod(methodName, BindingFlags.NonPublic | BindingFlags.Static)!
            .GetParameters();
    }

    // ─── Type-inference fallback ──────────────────────────────────────────────

    [Fact]
    public void Resolve_IntParam_ReturnsInt()
    {
        var args = SharedParameterStrategyResolver.Resolve(ParamsOf(nameof(IntParamMethod)), MakeData());
        Assert.IsType<int>(args[0]);
    }

    [Fact]
    public void Resolve_BoolParam_ReturnsBool()
    {
        var args = SharedParameterStrategyResolver.Resolve(ParamsOf(nameof(BoolParamMethod)), MakeData());
        Assert.IsType<bool>(args[0]);
    }

    [Fact]
    public void Resolve_StringParam_ReturnsString()
    {
        var args = SharedParameterStrategyResolver.Resolve(ParamsOf(nameof(StringParamMethod)), MakeData());
        Assert.IsType<string>(args[0]);
    }

    [Fact]
    public void Resolve_FloatParam_ReturnsFloat()
    {
        var args = SharedParameterStrategyResolver.Resolve(ParamsOf(nameof(FloatParamMethod)), MakeData());
        Assert.IsType<float>(args[0]);
    }

    [Fact]
    public void Resolve_DoubleParam_ReturnsDouble()
    {
        var args = SharedParameterStrategyResolver.Resolve(ParamsOf(nameof(DoubleParamMethod)), MakeData());
        Assert.IsType<double>(args[0]);
    }

    [Fact]
    public void Resolve_ListIntParam_ReturnsListOfInt()
    {
        var args = SharedParameterStrategyResolver.Resolve(ParamsOf(nameof(ListIntParamMethod)), MakeData());
        Assert.IsType<List<int>>(args[0]);
    }

    [Fact]
    public void Resolve_EnumParam_ReturnsValidEnumValue()
    {
        var args = SharedParameterStrategyResolver.Resolve(ParamsOf(nameof(DayOfWeekParamMethod)), MakeData());
        Assert.IsType<DayOfWeek>(args[0]);
        Assert.Contains((DayOfWeek)args[0], Enum.GetValues<DayOfWeek>());
    }

    [Fact]
    public void Resolve_NullableIntParam_CanReturnNull()
    {
        var parameters = ParamsOf(nameof(NullableIntParamMethod));
        var seenNull = false;

        for (var i = 0; i < 200 && !seenNull; i++)
        {
            var args = SharedParameterStrategyResolver.Resolve(parameters, MakeData((ulong)i));
            if (args[0] is null) { seenNull = true; }
        }

        Assert.True(seenNull, "Expected at least one null value from nullable int? strategy");
    }

    [Fact]
    public void Resolve_NullableIntParam_CanReturnNonNullInt()
    {
        var parameters = ParamsOf(nameof(NullableIntParamMethod));
        var seenNonNull = false;

        for (var i = 0; i < 200 && !seenNonNull; i++)
        {
            var args = SharedParameterStrategyResolver.Resolve(parameters, MakeData((ulong)i));
            if (args[0] is not null)
            {
                Assert.IsType<int>(args[0]);
                seenNonNull = true;
            }
        }

        Assert.True(seenNonNull, "Expected at least one non-null int value from nullable int? strategy");
    }

    [Fact]
    public void Resolve_UnsupportedType_ThrowsWithTypeName()
    {
        var ex = Assert.Throws<ConjectureException>(
            () => SharedParameterStrategyResolver.Resolve(ParamsOf(nameof(TimeProviderParamMethod)), MakeData()));
        Assert.Contains("TimeProvider", ex.Message);
    }

    // ─── [From<T>] resolution ─────────────────────────────────────────────────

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
    public void Resolve_FromAttribute_TypeMismatch_ThrowsConjectureException()
    {
        var parameters = ParamsOf(nameof(WrongProviderType));

        var ex = Assert.Throws<ConjectureException>(
            () => SharedParameterStrategyResolver.Resolve(parameters, MakeData()));

        Assert.Contains("string", ex.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("int", ex.Message, StringComparison.OrdinalIgnoreCase);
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

    // ─── [FromMethod] resolution ─────────────────────────────────────────────

    [Fact]
    public void Resolve_FromMethod_DrawsFromNamedStaticMethod()
    {
        var parameters = ParamsOf(nameof(WithEvenInts));

        for (var i = 0; i < 20; i++)
        {
            var args = SharedParameterStrategyResolver.Resolve(parameters, MakeData((ulong)i));
            var value = Assert.IsType<int>(args[0]);
            Assert.Equal(0, value % 2);
            Assert.InRange(value, 0, 50);
        }
    }

    [Fact]
    public void Resolve_FromMethod_MissingMethod_ThrowsWithMethodNameInMessage()
    {
        var parameters = ParamsOf(nameof(WithMissingMethod));

        var ex = Assert.Throws<ConjectureException>(
            () => SharedParameterStrategyResolver.Resolve(parameters, MakeData()));

        Assert.Contains("NoSuchMethod", ex.Message);
    }

    [Fact]
    public void Resolve_FromMethod_NonStaticMethod_ThrowsClearError()
    {
        var parameters = ParamsOf(nameof(WithNonStaticFactory));

        var ex = Assert.Throws<ConjectureException>(
            () => SharedParameterStrategyResolver.Resolve(parameters, MakeData()));

        Assert.Contains("static", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Resolve_FromMethod_WrongReturnType_ThrowsClearError()
    {
        var parameters = ParamsOf(nameof(WithWrongReturnType));

        var ex = Assert.Throws<ConjectureException>(
            () => SharedParameterStrategyResolver.Resolve(parameters, MakeData()));

        Assert.Contains("Strategy<", ex.Message);
    }

    // ─── Limits ──────────────────────────────────────────────────────────────

    [Fact]
    public void Resolve_StrategyRange_StaysInTheRange()
    {
        var parameters = ParamsOf(nameof(Ranges));

        for (var i = 0; i < 200; i++)
        {
            var args = SharedParameterStrategyResolver.Resolve(parameters, MakeData((ulong)i));

            Assert.InRange(Assert.IsType<int>(args[0]), -3, 3);
            Assert.InRange(Assert.IsType<byte>(args[1]), 200, 255);
            Assert.InRange(Assert.IsType<long>(args[2]), 1, 2);
            Assert.InRange(Assert.IsType<decimal>(args[3]), 0.1m, 0.3m);
            Assert.InRange(Assert.IsType<double>(args[4]), 0.1, 0.3);
            Assert.InRange(Assert.IsType<float>(args[5]), 1f, 2f);
            Assert.True(args[6] is null or 1 or 2);
            Assert.Equal(1, Assert.IsType<DateOnly>(args[7]).Month);
        }
    }

    [Fact]
    public void Resolve_StrategyStringLengthAndRegex_LimitTheString()
    {
        var parameters = ParamsOf(nameof(Texts));

        for (var i = 0; i < 100; i++)
        {
            var args = SharedParameterStrategyResolver.Resolve(parameters, MakeData((ulong)i));

            Assert.InRange(Assert.IsType<string>(args[0]).Length, 2, 4);
            Assert.Matches("^[ab]{3}$", Assert.IsType<string>(args[1]));
        }
    }

    [Fact]
    public void Resolve_StrategySize_LimitsTheNumberOfItems()
    {
        var parameters = ParamsOf(nameof(Sizes));
        HashSet<int> seen = [];
        for (var i = 0; i < 100; i++)
        {
            var sizes = SharedParameterStrategyResolver.Resolve(parameters, MakeData((ulong)i)).Select(static items => ((IEnumerable)items).Cast<object>().Count()).ToList();

            Assert.All(sizes, static size => Assert.InRange(size, 2, 4));
            seen.UnionWith(sizes);
        }

        Assert.Equal([2, 3, 4], seen.Order());
    }

    [Fact]
    public void Resolve_StrategyRegexWithFullUnicode_UsesIt()
    {
        var parameters = ParamsOf(nameof(FullRegex));

        var texts = Enumerable.Range(0, 50).Select(i => (string)SharedParameterStrategyResolver.Resolve(parameters, MakeData((ulong)i))[0]).ToList();

        Assert.All(texts, static s => Assert.Matches(@"^\d$", s));
        Assert.Contains(texts, static s => s[0] > '9');
    }

    [Fact]
    public void Resolve_ProviderThrows_SaysSoWithoutAnExample()
    {
        var ex = Assert.Throws<ConjectureException>(() => SharedParameterStrategyResolver.Resolve(ParamsOf(nameof(FromBroken)), MakeData()));

        Assert.StartsWith("Parameter 'n' has no strategy. ", ex.Message);
        Assert.IsType<ArgumentOutOfRangeException>(ex.InnerException);
    }

    [Theory]
    [InlineData(nameof(RangeOnString), "Parameter 's' has no strategy. [StrategyRange] needs a number, date or time, but the parameter is string.")]
    [InlineData(nameof(RangeOnEnum), "Parameter 'day' has no strategy. [StrategyRange] needs a number, date or time, but the parameter is DayOfWeek.")]
    [InlineData(nameof(LengthOnInt), "Parameter 'n' has no strategy. [StrategyStringLength] needs a string, but the parameter is int.")]
    [InlineData(nameof(TwoLimits), "Parameter 'n' has no strategy. [StrategyRegex] and [StrategyStringLength] both choose its values. Use one of them.")]
    [InlineData(nameof(RegexOnInt), "Parameter 'n' has no strategy. [StrategyRegex] needs a string, but the parameter is int.")]
    [InlineData(nameof(SizeOnString), "Parameter 's' has no strategy. [StrategySize] needs an array, list, set or dictionary, but the parameter is string.")]
    [InlineData(nameof(SizeAndLength), "Parameter 's' has no strategy. [StrategySize] and [StrategyStringLength] both choose its values. Use one of them.")]
    public void Resolve_LimitOnOtherType_ThrowsClearError(string method, string message)
    {
        var parameters = ParamsOf(method);

        var ex = Assert.Throws<ConjectureException>(() => SharedParameterStrategyResolver.Resolve(parameters, MakeData()));

        Assert.Equal(message, ex.Message);
    }

    [Fact]
    public void Resolve_StrategySizeInTheWrongOrder_Throws()
    {
        var ex = Assert.Throws<ConjectureException>(() => SharedParameterStrategyResolver.Resolve(ParamsOf(nameof(WrongSize)), MakeData()));

        Assert.StartsWith("Parameter 'xs' has no strategy.", ex.Message);
    }
}