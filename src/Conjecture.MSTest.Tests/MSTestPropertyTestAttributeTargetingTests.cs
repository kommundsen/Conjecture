// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using Microsoft.VisualStudio.TestTools.UnitTesting;


namespace Conjecture.MSTest.Tests;

[TestClass]
public class MSTestPropertyTestAttributeTargetingTests
{
    [TestMethod]
    public void Targeting_Default_IsTrue()
    {
        PropertyTestAttribute attr = new();

        Assert.IsTrue(attr.UseTargeting);
    }

    [TestMethod]
    public void Targeting_CanBeSetToFalse()
    {
        PropertyTestAttribute attr = new() { UseTargeting = false };

        Assert.IsFalse(attr.UseTargeting);
    }

    [TestMethod]
    public void TargetingProportion_Default_IsPointFive()
    {
        PropertyTestAttribute attr = new();

        Assert.AreEqual(0.5, attr.TargetingProportion);
    }

    [TestMethod]
    public void TargetingProportion_CanBeSet()
    {
        PropertyTestAttribute attr = new() { TargetingProportion = 0.25 };

        Assert.AreEqual(0.25, attr.TargetingProportion);
    }
}