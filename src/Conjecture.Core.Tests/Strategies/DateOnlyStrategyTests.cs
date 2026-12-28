// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using Conjecture;
using Conjecture.Internal;

namespace Conjecture.Core.Tests.Strategies;

public class DateOnlyStrategyTests
{
    [Fact]
    public void DateOnlys_MinGreaterThanMax_Throws()
    {
        DateOnly later = new(2030, 1, 1);
        DateOnly earlier = new(2020, 1, 1);

        Assert.Throws<ArgumentOutOfRangeException>(() => Strategy.DateOnlys(later, earlier));
    }
}