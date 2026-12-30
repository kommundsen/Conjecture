// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

namespace Conjecture.MSTest.Tests;

[TestClass]
public class MSTestPropertyTestAttributeTests
{
    [TestMethod]
    public void PropertyTestAttribute_InheritsTestMethodAttribute()
    {
        PropertyTestAttribute attr = new();
        Assert.IsInstanceOfType<global::Microsoft.VisualStudio.TestTools.UnitTesting.TestMethodAttribute>(attr);
    }

    [TestMethod]
    public void PropertyTestAttribute_DefaultMaxExamples_Is100()
    {
        PropertyTestAttribute attr = new();
        Assert.AreEqual(100, attr.MaxExamples);
    }

    [TestMethod]
    public void PropertyTestAttribute_DefaultSeed_IsZero()
    {
        PropertyTestAttribute attr = new();
        Assert.AreEqual(0UL, attr.Seed);
    }

    [TestMethod]
    public void PropertyTestAttribute_DefaultDatabase_IsTrue()
    {
        PropertyTestAttribute attr = new();
        Assert.IsTrue(attr.SaveExamples);
    }

    [TestMethod]
    public void PropertyTestAttribute_DefaultDeadlineMs_IsZero()
    {
        PropertyTestAttribute attr = new();
        Assert.AreEqual(0, attr.DeadlineMilliseconds);
    }

    [TestMethod]
    public void PropertyTestAttribute_MaxExamples_CanBeSet()
    {
        PropertyTestAttribute attr = new() { MaxExamples = 500 };
        Assert.AreEqual(500, attr.MaxExamples);
    }

    [TestMethod]
    public void PropertyTestAttribute_Seed_CanBeSet()
    {
        PropertyTestAttribute attr = new() { Seed = 0xDEADBEEFUL };
        Assert.AreEqual(0xDEADBEEFUL, attr.Seed);
    }

    [TestMethod]
    public void PropertyTestAttribute_Database_CanBeSetFalse()
    {
        PropertyTestAttribute attr = new() { SaveExamples = false };
        Assert.IsFalse(attr.SaveExamples);
    }

    [TestMethod]
    public void PropertyTestAttribute_TimeLimitSeconds_CanBeSet()
    {
        PropertyTestAttribute attr = new() { TimeLimitSeconds = 20 };
        Assert.AreEqual(20, attr.TimeLimitSeconds);
        Assert.AreEqual(0, new PropertyTestAttribute().TimeLimitSeconds);
    }

    [TestMethod]
    public void PropertyTestAttribute_DeadlineMs_CanBeSet()
    {
        PropertyTestAttribute attr = new() { DeadlineMilliseconds = 5000 };
        Assert.AreEqual(5000, attr.DeadlineMilliseconds);
    }

    [TestMethod]
    public void PropertyTestAttribute_AttributeUsage_TargetsMethod()
    {
        var usage = typeof(PropertyTestAttribute)
            .GetCustomAttributes(typeof(AttributeUsageAttribute), inherit: false)
            .OfType<AttributeUsageAttribute>()
            .SingleOrDefault();

        Assert.IsNotNull(usage);
        Assert.IsTrue(usage!.ValidOn.HasFlag(AttributeTargets.Method));
    }

    [TestMethod]
    public void PropertyTestAttribute_AttributeUsage_AllowMultipleFalse()
    {
        var usage = typeof(PropertyTestAttribute)
            .GetCustomAttributes(typeof(AttributeUsageAttribute), inherit: false)
            .OfType<AttributeUsageAttribute>()
            .SingleOrDefault();

        Assert.IsNotNull(usage);
        Assert.IsFalse(usage!.AllowMultiple);
    }
}