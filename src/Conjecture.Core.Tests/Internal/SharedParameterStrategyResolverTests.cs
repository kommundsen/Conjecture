// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Reflection;

using Conjecture;
using Conjecture.Internal;

namespace Conjecture.Core.Tests.Internal;

public class SharedParameterStrategyResolverTests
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

    // ─── Factory methods used as [FromMethod] targets ───────────────────────

    public static Strategy<int> EvenInts() =>
        Strategy.Integers<int>(0, 25).Select(n => n * 2);

    public Strategy<int> NonStaticFactory() => Strategy.Integers<int>();

    public static string WrongReturnTypeFactory() => "not a strategy";

    // ─── Helper stubs for ParameterInfo extraction ───────────────────────────

#pragma warning disable IDE0060
    private static void IntParamMethod(int n) { }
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
        public Strategy<string> Create() => Strategy.Constant<string>(null!);
    }

    public sealed class Registered;

    [GenerateStrategy]
    public sealed class RegisteredStrategyProvider : IStrategyProvider<Registered>
    {
        public Strategy<Registered> Create() => Strategy.Constant<Registered>(null!);
    }

    public static Strategy<string> NullStrings() => Strategy.Constant<string>(null!);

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

    private static ParameterInfo[] ParamsOf(string methodName) =>
        typeof(SharedParameterStrategyResolverTests)
            .GetMethod(methodName, BindingFlags.NonPublic | BindingFlags.Static)!
            .GetParameters();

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
    public void Resolve_UnsupportedType_ThrowsNotSupportedExceptionWithTypeName()
    {
        var ex = Assert.Throws<NotSupportedException>(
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
    public void Resolve_FromAttribute_TypeMismatch_ThrowsInvalidOperationException()
    {
        var parameters = ParamsOf(nameof(WrongProviderType));

        var ex = Assert.Throws<InvalidOperationException>(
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

        var ex = Assert.Throws<InvalidOperationException>(
            () => SharedParameterStrategyResolver.Resolve(parameters, MakeData()));

        Assert.Contains("NoSuchMethod", ex.Message);
    }

    [Fact]
    public void Resolve_FromMethod_NonStaticMethod_ThrowsClearError()
    {
        var parameters = ParamsOf(nameof(WithNonStaticFactory));

        var ex = Assert.Throws<InvalidOperationException>(
            () => SharedParameterStrategyResolver.Resolve(parameters, MakeData()));

        Assert.Contains("static", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Resolve_FromMethod_WrongReturnType_ThrowsClearError()
    {
        var parameters = ParamsOf(nameof(WithWrongReturnType));

        var ex = Assert.Throws<InvalidOperationException>(
            () => SharedParameterStrategyResolver.Resolve(parameters, MakeData()));

        Assert.Contains("Strategy<", ex.Message);
    }
}