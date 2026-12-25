// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using Conjecture;

namespace Conjecture.Core.Tests;

public class GenerateStrategyAttributeTests
{
    [GenerateStrategy]
    private partial record AnnotatedRecord(int X, string Y);

    [GenerateStrategy]
    private partial class AnnotatedClass { }

    [GenerateStrategy]
    private partial struct AnnotatedStruct { }

    [Fact]
    public void GenerateStrategyAttribute_IsSealed()
    {
        Assert.True(typeof(GenerateStrategyAttribute).IsSealed);
    }

    [Fact]
    public void GenerateStrategyAttribute_IsAttribute()
    {
        Assert.True(typeof(GenerateStrategyAttribute).IsSubclassOf(typeof(Attribute)));
    }

    [Fact]
    public void GenerateStrategyAttribute_TargetsClassAndStruct()
    {
        var usage = typeof(GenerateStrategyAttribute)
            .GetCustomAttributes(typeof(AttributeUsageAttribute), inherit: false)
            .Cast<AttributeUsageAttribute>()
            .Single();

        Assert.True(usage.ValidOn.HasFlag(AttributeTargets.Class));
        Assert.True(usage.ValidOn.HasFlag(AttributeTargets.Struct));
    }

    [Fact]
    public void GenerateStrategyAttribute_DoesNotAllowMultiple()
    {
        var usage = typeof(GenerateStrategyAttribute)
            .GetCustomAttributes(typeof(AttributeUsageAttribute), inherit: false)
            .Cast<AttributeUsageAttribute>()
            .Single();

        Assert.False(usage.AllowMultiple);
    }

    [Fact]
    public void GenerateStrategyAttribute_IsMarker_NoConstructorParameters()
    {
        var ctors = typeof(GenerateStrategyAttribute)
            .GetConstructors();

        Assert.Single(ctors);
        Assert.Empty(ctors[0].GetParameters());
    }

    [Fact]
    public void GenerateStrategyAttribute_CanApplyToRecord()
    {
        var attrs = typeof(AnnotatedRecord)
            .GetCustomAttributes(typeof(GenerateStrategyAttribute), inherit: false)
            .Cast<GenerateStrategyAttribute>()
            .ToArray();

        Assert.Single(attrs);
    }

    [Fact]
    public void GenerateStrategyAttribute_CanApplyToClass()
    {
        var attrs = typeof(AnnotatedClass)
            .GetCustomAttributes(typeof(GenerateStrategyAttribute), inherit: false)
            .Cast<GenerateStrategyAttribute>()
            .ToArray();

        Assert.Single(attrs);
    }

    [Fact]
    public void GenerateStrategyAttribute_CanApplyToStruct()
    {
        var attrs = typeof(AnnotatedStruct)
            .GetCustomAttributes(typeof(GenerateStrategyAttribute), inherit: false)
            .Cast<GenerateStrategyAttribute>()
            .ToArray();

        Assert.Single(attrs);
    }
}