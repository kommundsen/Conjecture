// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using Conjecture;

namespace Conjecture.Core.Tests;

public class GenerateStrategyAttributeTests
{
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
}