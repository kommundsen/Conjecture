// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using Xunit;

namespace Conjecture.Xunit.V3.Tests;

public class PropertyTestAttributeSettingsTests
{
    [Fact]
    public void Database_DefaultsToTrue()
    {
        PropertyTestAttribute attr = new();

        Assert.True(attr.SaveExamples);
    }

    [Fact]
    public void Database_CanBeSetToFalse()
    {
        PropertyTestAttribute attr = new() { SaveExamples = false };

        Assert.False(attr.SaveExamples);
    }

    [Fact]
    public void DeadlineMs_DefaultsZero()
    {
        PropertyTestAttribute attr = new();

        Assert.Equal(0, attr.DeadlineMilliseconds);
    }

    [Fact]
    public void TimeLimitSeconds_CanBeSet()
    {
        PropertyTestAttribute attr = new() { TimeLimitSeconds = 20 };
        Assert.Equal(20, attr.TimeLimitSeconds);
        Assert.Equal(0, new PropertyTestAttribute().TimeLimitSeconds);
    }

    [Fact]
    public void DeadlineMs_CanBeSet()
    {
        PropertyTestAttribute attr = new() { DeadlineMilliseconds = 500 };

        Assert.Equal(500, attr.DeadlineMilliseconds);
    }
}