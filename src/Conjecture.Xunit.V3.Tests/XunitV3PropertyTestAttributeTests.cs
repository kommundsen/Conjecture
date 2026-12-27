// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using Conjecture;

using Xunit;

namespace Conjecture.Xunit.V3.Tests;

public class XunitV3PropertyTestAttributeTests
{
    [Fact]
    public void PropertyTestAttribute_DefaultMaxExamples_Is100()
    {
        PropertyTestAttribute attr = new();
        Assert.Equal(100, attr.MaxExamples);
    }

    [Fact]
    public void PropertyTestAttribute_DefaultSeed_IsZero()
    {
        PropertyTestAttribute attr = new();
        Assert.Equal(0UL, attr.Seed);
    }

    [Fact]
    public void PropertyTestAttribute_DefaultDatabase_IsTrue()
    {
        PropertyTestAttribute attr = new();
        Assert.True(attr.SaveExamples);
    }

    [Fact]
    public void PropertyTestAttribute_DefaultDeadlineMs_IsZero()
    {
        PropertyTestAttribute attr = new();
        Assert.Equal(0, attr.DeadlineMilliseconds);
    }

    [Fact]
    public void PropertyTestAttribute_InheritsFromFactAttribute()
    {
        PropertyTestAttribute attr = new();
        Assert.IsAssignableFrom<global::Xunit.FactAttribute>(attr);
    }

    [Fact]
    public void PropertyTestAttribute_AttributeUsage_AllowMultipleFalse()
    {
        var usage = typeof(PropertyTestAttribute)
            .GetCustomAttributes(typeof(AttributeUsageAttribute), inherit: false)
            .OfType<AttributeUsageAttribute>()
            .SingleOrDefault();

        Assert.NotNull(usage);
        Assert.False(usage.AllowMultiple);
    }

    [Fact]
    public void PropertyTestAttribute_AttributeUsage_TargetsMethod()
    {
        var usage = typeof(PropertyTestAttribute)
            .GetCustomAttributes(typeof(AttributeUsageAttribute), inherit: false)
            .OfType<AttributeUsageAttribute>()
            .SingleOrDefault();

        Assert.NotNull(usage);
        Assert.True(usage.ValidOn.HasFlag(AttributeTargets.Method));
    }

    [Fact]
    public void PropertyTestAttribute_Seed_CanBeSet()
    {
        PropertyTestAttribute attr = new() { Seed = 42UL };
        Assert.Equal(42UL, attr.Seed);
    }

    [Fact]
    public void PropertyTestAttribute_MaxExamples_CanBeSet()
    {
        PropertyTestAttribute attr = new() { MaxExamples = 200 };
        Assert.Equal(200, attr.MaxExamples);
    }

    [Fact]
    public void PropertyTestAttribute_DeadlineMs_CanBeSet()
    {
        PropertyTestAttribute attr = new() { DeadlineMilliseconds = 5000 };
        Assert.Equal(5000, attr.DeadlineMilliseconds);
    }
}