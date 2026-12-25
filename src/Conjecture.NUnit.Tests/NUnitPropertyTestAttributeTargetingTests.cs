// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using NUnit.Framework;


namespace Conjecture.NUnit.Tests;

[TestFixture]
public class NUnitPropertyTestAttributeTargetingTests
{
    [Test]
    public void Targeting_Default_IsTrue()
    {
        PropertyTestAttribute attr = new();

        Assert.That(attr.UseTargeting, Is.True);
    }

    [Test]
    public void Targeting_CanBeSetToFalse()
    {
        PropertyTestAttribute attr = new() { UseTargeting = false };

        Assert.That(attr.UseTargeting, Is.False);
    }

    [Test]
    public void TargetingProportion_Default_IsPointFive()
    {
        PropertyTestAttribute attr = new();

        Assert.That(attr.TargetingProportion, Is.EqualTo(0.5));
    }

    [Test]
    public void TargetingProportion_CanBeSet()
    {
        PropertyTestAttribute attr = new() { TargetingProportion = 0.25 };

        Assert.That(attr.TargetingProportion, Is.EqualTo(0.25));
    }
}