// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using Conjecture;

namespace Conjecture.Core.Tests;

public class ConjectureSettingsTests
{
    [Fact]
    public void Default_MaxExamples_Is100()
    {
        var settings = new ConjectureSettings();
        Assert.Equal(100, settings.MaxExamples);
    }

    [Fact]
    public void Default_Seed_IsNull()
    {
        var settings = new ConjectureSettings();
        Assert.Null(settings.Seed);
    }

    [Fact]
    public void MaxExamples_Zero_ThrowsArgumentOutOfRangeException()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new ConjectureSettings { MaxExamples = 0 });
    }

    [Fact]
    public void MaxExamples_Negative_ThrowsArgumentOutOfRangeException()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new ConjectureSettings { MaxExamples = -1 });
    }
}