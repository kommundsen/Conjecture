// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using Conjecture;

using Xunit;

namespace Conjecture.Xunit.V3.Tests;

public class XunitV3PropertyTestAttributeTargetingTests
{
    [Fact]
    public void Targeting_Default_IsTrue()
    {
        PropertyTestAttribute attr = new();

        Assert.True(attr.UseTargeting);
    }

    [Fact]
    public void Targeting_CanBeSetToFalse()
    {
        PropertyTestAttribute attr = new() { UseTargeting = false };

        Assert.False(attr.UseTargeting);
    }

    [Fact]
    public void TargetingProportion_Default_IsPointFive()
    {
        PropertyTestAttribute attr = new();

        Assert.Equal(0.5, attr.TargetingProportion);
    }

    [Fact]
    public void TargetingProportion_CanBeSet()
    {
        PropertyTestAttribute attr = new() { TargetingProportion = 0.25 };

        Assert.Equal(0.25, attr.TargetingProportion);
    }
}