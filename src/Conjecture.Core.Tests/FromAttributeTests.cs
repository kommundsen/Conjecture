// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Reflection;

using Conjecture;

namespace Conjecture.Core.Tests;

public class FromAttributeTests
{
    private sealed class PositiveIntsProvider : IStrategyProvider<int>
    {
        public Strategy<int> Create() => Strategy.Integers<int>(1, int.MaxValue);
    }

    [Fact]
    public void FromAttribute_TargetsParameterOnly()
    {
        var usage = typeof(FromAttribute<PositiveIntsProvider>)
            .GetCustomAttributes(typeof(AttributeUsageAttribute), inherit: false)
            .Cast<AttributeUsageAttribute>()
            .Single();

        Assert.True(usage.ValidOn.HasFlag(AttributeTargets.Parameter));
        Assert.False(usage.ValidOn.HasFlag(AttributeTargets.Method));
        Assert.False(usage.ValidOn.HasFlag(AttributeTargets.Class));
    }

    [Fact]
    public void FromAttribute_DoesNotAllowMultiple()
    {
        var usage = typeof(FromAttribute<PositiveIntsProvider>)
            .GetCustomAttributes(typeof(AttributeUsageAttribute), inherit: false)
            .Cast<AttributeUsageAttribute>()
            .Single();

        Assert.False(usage.AllowMultiple);
    }
}