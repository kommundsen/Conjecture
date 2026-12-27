// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using Conjecture.Internal;

namespace Conjecture.Core.Tests.Internal;

public class SetUpCostTests
{
    [Fact]
    public void SlowSetUp_IsDescribed()
    {
        var hint = SetUpCost.Describe(TimeSpan.FromSeconds(55), 1000, TimeSpan.FromSeconds(58.24), "a class fixture");

        Assert.Equal(
            "Setup and cleanup took 55.0 of 58.2 seconds, because they ran for each of 1,000 examples. If the examples can share the slow part, move it to a class fixture, which runs once.",
            hint);
    }

    [Theory]
    [InlineData(5000, 1, 5000)] // One example, which a shared setup needs too
    [InlineData(900, 100, 950)] // Not noticeable
    [InlineData(5000, 100, 20000)] // Most of the time goes to the tests
    [InlineData(5000, 100000, 6000)] // Only the time of the test framework
    public void OtherSetUp_IsNotMentioned(int setUpMilliseconds, int examples, int totalMilliseconds)
    {
        Assert.Null(SetUpCost.Describe(
            TimeSpan.FromMilliseconds(setUpMilliseconds), examples, TimeSpan.FromMilliseconds(totalMilliseconds), "a class fixture"));
    }
}
