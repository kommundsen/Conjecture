// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Reflection;

using Conjecture.Core;
using Conjecture.Core.Internal;

using Xunit;

namespace Conjecture.Core.Tests.Internal;

public class FromMethodAttributeResolverTests
{
    private static ConjectureData MakeData(ulong seed = 42UL) =>
        ConjectureData.ForGeneration(new SplittableRandom(seed));

    // ─── Factory methods used by helper params below ──────────────────────────

    public static Strategy<int> EvenInts() =>
        Strategy.Integers<int>(0, 25).Select(n => n * 2);

    public Strategy<int> NonStaticFactory() => Strategy.Integers<int>();

    public static string WrongReturnType() => "not a strategy";

    // ─── Helper stubs with [FromMethod] on parameters ────────────────────────

#pragma warning disable IDE0060
    private static void WithEvenInts([FromMethod(nameof(EvenInts))] int n) { }

    private static void WithMissingMethod([FromMethod("NoSuchMethod")] int n) { }

    private static void WithNonStaticFactory([FromMethod(nameof(NonStaticFactory))] int n) { }

    private static void WithWrongReturnType([FromMethod(nameof(WrongReturnType))] int n) { }
#pragma warning restore IDE0060

    private static ParameterInfo[] ParamsOf(string methodName) =>
        typeof(FromMethodAttributeResolverTests)
            .GetMethod(methodName, BindingFlags.NonPublic | BindingFlags.Static)!
            .GetParameters();

    // ─── Happy path ───────────────────────────────────────────────────────────

    [Fact]
    public void Resolve_StaticFactoryMethod_DrawsFromMethod()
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

    // ─── Missing method ───────────────────────────────────────────────────────

    [Fact]
    public void Resolve_MissingMethod_ThrowsWithMethodNameInMessage()
    {
        var parameters = ParamsOf(nameof(WithMissingMethod));

        var ex = Assert.Throws<InvalidOperationException>(
            () => SharedParameterStrategyResolver.Resolve(parameters, MakeData()));

        Assert.Contains("NoSuchMethod", ex.Message);
    }

    // ─── Non-static method ────────────────────────────────────────────────────

    [Fact]
    public void Resolve_NonStaticMethod_ThrowsClearError()
    {
        var parameters = ParamsOf(nameof(WithNonStaticFactory));

        var ex = Assert.Throws<InvalidOperationException>(
            () => SharedParameterStrategyResolver.Resolve(parameters, MakeData()));

        Assert.Contains("static", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    // ─── Wrong return type ────────────────────────────────────────────────────

    [Fact]
    public void Resolve_WrongReturnType_ThrowsClearError()
    {
        var parameters = ParamsOf(nameof(WithWrongReturnType));

        var ex = Assert.Throws<InvalidOperationException>(
            () => SharedParameterStrategyResolver.Resolve(parameters, MakeData()));

        Assert.Contains("Strategy<", ex.Message);
    }
}