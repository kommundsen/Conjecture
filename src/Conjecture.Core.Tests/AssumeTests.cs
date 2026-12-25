// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using Conjecture;
using Conjecture.Internal;

namespace Conjecture.Core.Tests;

public class AssumeTests
{
    [Fact]
    public void That_True_DoesNotThrow()
    {
        Property.Assume(true); // no exception
    }

    [Fact]
    public void That_False_ThrowsUnsatisfiedAssumptionException()
    {
        Assert.Throws<UnsatisfiedAssumptionException>(() => Property.Assume(false));
    }

    [Fact]
    public async Task That_False_InsideTestRunner_SkipsExampleAndDoesNotCountTowardMaxExamples()
    {
        var validCount = 0;
        var totalCalls = 0;
        ConjectureSettings settings = new() { MaxExamples = 3, Seed = 1UL };

        await TestRunner.Run(settings, data =>
        {
            totalCalls++;
            var x = (int)data.NextInteger(0, 10);
            Property.Assume(x % 2 == 0); // skip odd values
            validCount++;
        });

        Assert.Equal(3, validCount);
        Assert.True(totalCalls > 3); // some calls were skipped
    }
}