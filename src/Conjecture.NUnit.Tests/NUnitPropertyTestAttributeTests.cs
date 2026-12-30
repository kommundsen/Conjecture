// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using NUnit.Framework;
using NUnit.Framework.Interfaces;


namespace Conjecture.NUnit.Tests;

[TestFixture]
public class NUnitPropertyTestAttributeTests
{
    [Test]
    public void PropertyTestAttribute_DefaultMaxExamples_Is100()
    {
        PropertyTestAttribute attr = new();
        Assert.That(attr.MaxExamples, Is.EqualTo(100));
    }

    [Test]
    public void PropertyTestAttribute_DefaultSeed_IsZero()
    {
        PropertyTestAttribute attr = new();
        Assert.That(attr.Seed, Is.EqualTo(0UL));
    }

    [Test]
    public void PropertyTestAttribute_DefaultDatabase_IsTrue()
    {
        PropertyTestAttribute attr = new();
        Assert.That(attr.SaveExamples, Is.True);
    }

    [Test]
    public void PropertyTestAttribute_DefaultDeadlineMs_IsZero()
    {
        PropertyTestAttribute attr = new();
        Assert.That(attr.DeadlineMilliseconds, Is.EqualTo(0));
    }

    [Test]
    public void PropertyTestAttribute_MaxExamples_CanBeSet()
    {
        PropertyTestAttribute attr = new() { MaxExamples = 200 };
        Assert.That(attr.MaxExamples, Is.EqualTo(200));
    }

    [Test]
    public void PropertyTestAttribute_Seed_CanBeSet()
    {
        PropertyTestAttribute attr = new() { Seed = 42UL };
        Assert.That(attr.Seed, Is.EqualTo(42UL));
    }

    [Test]
    public void PropertyTestAttribute_TimeLimitSeconds_CanBeSet()
    {
        PropertyTestAttribute attr = new() { TimeLimitSeconds = 20 };
        Assert.That(attr.TimeLimitSeconds, Is.EqualTo(20));
        Assert.That(new PropertyTestAttribute().TimeLimitSeconds, Is.Zero);
    }

    [Test]
    public void PropertyTestAttribute_DeadlineMs_CanBeSet()
    {
        PropertyTestAttribute attr = new() { DeadlineMilliseconds = 5000 };
        Assert.That(attr.DeadlineMilliseconds, Is.EqualTo(5000));
    }

    [Test]
    public void PropertyTestAttribute_AttributeUsage_AllowMultipleFalse()
    {
        var usage = typeof(PropertyTestAttribute)
            .GetCustomAttributes(typeof(AttributeUsageAttribute), inherit: false)
            .OfType<AttributeUsageAttribute>()
            .SingleOrDefault();

        Assert.That(usage, Is.Not.Null);
        Assert.That(usage!.AllowMultiple, Is.False);
    }

    [Test]
    public void PropertyTestAttribute_AttributeUsage_TargetsMethod()
    {
        var usage = typeof(PropertyTestAttribute)
            .GetCustomAttributes(typeof(AttributeUsageAttribute), inherit: false)
            .OfType<AttributeUsageAttribute>()
            .SingleOrDefault();

        Assert.That(usage, Is.Not.Null);
        Assert.That(usage!.ValidOn.HasFlag(AttributeTargets.Method), Is.True);
    }

    [Test]
    public void PropertyTestAttribute_ImplementsITestBuilder()
    {
        PropertyTestAttribute attr = new();
        Assert.That(attr, Is.InstanceOf<ITestBuilder>());
    }
}