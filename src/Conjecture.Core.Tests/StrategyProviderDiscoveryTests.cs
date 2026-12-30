// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Reflection;

using Conjecture.Internal;

namespace Conjecture.Core.Tests;

public class StrategyProviderDiscoveryTests
{
    // ─── Domain type ─────────────────────────────────────────────────────────

    public record Person(string Name, int Age);

    // ─── Auto-discovered provider (carries [GenerateStrategy]) ──────────────────────

    [GenerateStrategy]
    public sealed class PersonStrategyProvider : IStrategyProvider<Person>
    {
        public Strategy<Person> Create()
        {
            return Strategy.Strings().Zip(Strategy.Integers<int>(0, 120), (name, age) => new Person(name, age));
        }
    }

    // ─── Sentinel provider (no [GenerateStrategy]) used in precedence test ───────────

    public sealed class SentinelPersonStrategyProvider : IStrategyProvider<Person>
    {
        public Strategy<Person> Create()
        {
            return Strategy.Integers<int>().Select(_ => new Person("SENTINEL", -999));
        }
    }

    // ─── Helper stubs ─────────────────────────────────────────────────────────

#pragma warning disable IDE0060
    private static void PersonParam(Person p) { }
    private static void FromSentinelPerson([From<SentinelPersonStrategyProvider>] Person p) { }
    private static void IntParam(int n) { }
#pragma warning restore IDE0060

    private static ConjectureData MakeData(ulong seed = 42UL)
    {
        return ConjectureData.ForGeneration(new SplittableRandom(seed));
    }

    private static ParameterInfo[] ParamsOf(string methodName)
    {
        return typeof(StrategyProviderDiscoveryTests)
            .GetMethod(methodName, BindingFlags.NonPublic | BindingFlags.Static)!
            .GetParameters();
    }

    // ─── Auto-discovery ───────────────────────────────────────────────────────

    [Fact]
    public void Resolve_PersonParam_WithProvider_ReturnsPerson()
    {
        var args = SharedParameterStrategyResolver.Resolve(ParamsOf(nameof(PersonParam)), MakeData());
        Assert.IsType<Person>(args[0]);
    }

    [Fact]
    public void Resolve_PersonParam_AutoDiscoveredValues_AreWithinProviderRange()
    {
        for (var i = 0; i < 30; i++)
        {
            var args = SharedParameterStrategyResolver.Resolve(ParamsOf(nameof(PersonParam)), MakeData((ulong)i));
            var person = Assert.IsType<Person>(args[0]);
            Assert.NotNull(person.Name);
            Assert.InRange(person.Age, 0, 120);
        }
    }

    // ─── Explicit [From<T>] takes precedence ─────────────────────────────────

    [Fact]
    public void Resolve_ExplicitFromAttribute_TakesPrecedenceOverAutoDiscovery()
    {
        var args = SharedParameterStrategyResolver.Resolve(ParamsOf(nameof(FromSentinelPerson)), MakeData());
        var person = Assert.IsType<Person>(args[0]);
        Assert.Equal("SENTINEL", person.Name);
        Assert.Equal(-999, person.Age);
    }

    // ─── Unrelated types still fall through to type-switch ───────────────────

    [Fact]
    public void Resolve_IntParam_NoProvider_FallsThroughToTypeInference()
    {
        var args = SharedParameterStrategyResolver.Resolve(ParamsOf(nameof(IntParam)), MakeData());
        Assert.IsType<int>(args[0]);
    }

    // ─── Shrinking integration ────────────────────────────────────────────────

    [Fact]
    public void Resolve_PersonParam_AutoDiscovery_IsDeterministicAcrossReplays()
    {
        var parameters = ParamsOf(nameof(PersonParam));
        var first = SharedParameterStrategyResolver.Resolve(parameters, MakeData(7UL));
        var second = SharedParameterStrategyResolver.Resolve(parameters, MakeData(7UL));

        var p1 = Assert.IsType<Person>(first[0]);
        var p2 = Assert.IsType<Person>(second[0]);
        Assert.Equal(p1, p2);
    }
}