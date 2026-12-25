// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using Conjecture.Core;
using Conjecture.Core.Internal;
using Conjecture.Xunit.V3;

using Xunit;

namespace Conjecture.Xunit.V3.Tests;

public class PropertyAttributeSettingsTests
{
    [Fact]
    public void Database_DefaultsToTrue()
    {
        PropertyAttribute attr = new();

        Assert.True(attr.Database);
    }

    [Fact]
    public void Database_CanBeSetToFalse()
    {
        PropertyAttribute attr = new() { Database = false };

        Assert.False(attr.Database);
    }

    [Fact]
    public void MaxStrategyRejections_DefaultsFive()
    {
        PropertyAttribute attr = new();

        Assert.Equal(5, attr.MaxStrategyRejections);
    }

    [Fact]
    public void MaxStrategyRejections_CanBeSet()
    {
        PropertyAttribute attr = new() { MaxStrategyRejections = 20 };

        Assert.Equal(20, attr.MaxStrategyRejections);
    }

    [Fact]
    public void DeadlineMs_DefaultsZero()
    {
        PropertyAttribute attr = new();

        Assert.Equal(0, attr.DeadlineMs);
    }

    [Fact]
    public void DeadlineMs_CanBeSet()
    {
        PropertyAttribute attr = new() { DeadlineMs = 500 };

        Assert.Equal(500, attr.DeadlineMs);
    }

    [Fact]
    public async Task TestRunner_Deadline_TerminatesLongRunningTest()
    {
        ConjectureSettings settings = new()
        {
            MaxExamples = 10_000,
            Deadline = TimeSpan.FromMilliseconds(50),
        };

        await Assert.ThrowsAsync<ConjectureException>(() =>
            TestRunner.Run(settings, data =>
            {
                _ = data.NextInteger(0, 100);
                Thread.Sleep(10);
            }));
    }
}