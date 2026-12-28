// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using Conjecture;
using Conjecture.Internal;

namespace Conjecture.Core.Tests.Strategies;

public class TimeOnlyStrategyTests
{
    [Fact]
    public void TimeOnlys_MinGreaterThanMax_Throws()
    {
        TimeOnly later = new(20, 0, 0);
        TimeOnly earlier = new(8, 0, 0);

        Assert.Throws<ArgumentOutOfRangeException>(() => Strategy.TimeOnlys(later, earlier));
    }
}