// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using NUnit.Framework;
using NUnit.Framework.Internal;
using NUnit.Framework.Internal.Builders;

namespace Conjecture.NUnit.Tests;

[TestFixture]
public class ImplicitFixtureTests
{
    // No [TestFixture] here: that is what the test is about.
    public class ClassWithoutTestFixture
    {
        [Conjecture.NUnit.Property]
        public void Passes(int x)
        {
            Assert.That(x, Is.EqualTo(x));
        }
    }

    [Test]
    public void Property_ClassWithoutTestFixture_IsFoundByNUnit()
    {
        var builder = new DefaultSuiteBuilder();

        Assert.That(builder.CanBuildFrom(new TypeWrapper(typeof(ClassWithoutTestFixture))), Is.True);
    }
}
