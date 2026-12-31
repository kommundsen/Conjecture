// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Runtime.CompilerServices;

using Conjecture.Interactive;

namespace Conjecture.Core.Tests;

/// <summary>Checks the rules in CONTEXT.md that leave room for more members after 1.0.</summary>
public sealed class PublicApiGrowthTests
{
    private static readonly Type[] PublicTypes = typeof(Strategy).Assembly.GetExportedTypes();

    [Theory]
    [InlineData(typeof(Counterexample<>))]
    [InlineData(typeof(ExecutedStep<>))]
    [InlineData(typeof(RecurringEventSeries))]
    [InlineData(typeof(SeededStrategy<>))]
    [InlineData(typeof(ShrinkStep<>))]
    [InlineData(typeof(ShrinkTraceResult<>))]
    [InlineData(typeof(StateMachineRun<>))]
    public void TypesThatConjectureCreates_CanGetMoreProperties(Type type)
    {
        Assert.Empty(type.GetConstructors());
        Assert.Null(type.GetMethod("Deconstruct"));
        Assert.All(type.GetProperties(), static property => Assert.Null(property.GetSetMethod()));
    }

    [Fact]
    public void SettingsOfAttributes_UseSet()
    {
        var initOnly = PublicTypes
            .Where(static type => type.IsSubclassOf(typeof(Attribute)))
            .SelectMany(static type => type.GetProperties())
            .Where(static property => property.GetSetMethod()?.ReturnParameter
                .GetRequiredCustomModifiers().Contains(typeof(IsExternalInit)) is true);

        Assert.Empty(initOnly.Select(static property => $"{property.DeclaringType!.Name}.{property.Name}"));
    }
}