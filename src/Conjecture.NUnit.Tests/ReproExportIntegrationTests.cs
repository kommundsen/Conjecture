// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using Conjecture;

using NUnit.Framework;
using NUnit.Framework.Interfaces;
using NUnit.Framework.Internal;
using NUnit.Framework.Internal.Commands;

#pragma warning disable IDE0060 // Properties must have a parameter.

namespace Conjecture.NUnit.Tests;

/// <summary>Runs failing properties through the adapter and reads the reproduction file.</summary>
[TestFixture]
public class ReproExportIntegrationTests
{
    [Test]
    public void PropertyTestAttribute_ExportReproduction_DefaultIsFalse()
    {
        PropertyTestAttribute attr = new();
        Assert.That(attr.ExportReproduction, Is.False);
    }

    [Test]
    public void PropertyTestAttribute_ReproductionPath_DefaultIsConjecturePath()
    {
        PropertyTestAttribute attr = new();
        Assert.That(attr.ReproductionPath, Is.EqualTo(".conjecture/repros/"));
    }

    [Test]
    public void FailingProperty_WritesATestWithItsValues()
    {
        var file = Export(nameof(Fixture.Fails));

        Assert.That(file, Does.Contain("[Test]").And.Contain("    int x = 6;"));
        Assert.That(file, Does.Contain("    Assert.That(new Fixture().Fails(x), Is.True);"));
    }

    [Test]
    public void StrategyThrows_WritesTheValuesAsComments()
    {
        var file = Export(nameof(Fixture.CannotGenerate));

        Assert.That(file, Does.Contain("//   first = 0").And.Contain("//   second = <InvalidOperationException>"));
        Assert.That(file, Does.Contain("// System.InvalidOperationException: broken strategy"));
        Assert.That(file, Does.Not.Contain("[Test]"));
    }

    private static string Export(string methodName)
    {
        var folder = Directory.CreateTempSubdirectory("conjecture").FullName;
        try
        {
            PropertyTestAttribute attribute = new() { Seed = 1UL, ExportReproduction = true, ReproductionPath = folder };
            var test = ((ITestBuilder)attribute).BuildFrom(new MethodWrapper(typeof(Fixture), methodName), null).Single();
            using TestExecutionContext.IsolatedContext isolated = new();
            var context = TestExecutionContext.CurrentContext;
            context.CurrentTest = test;
            context.CurrentResult = test.MakeTestResult();
            context.TestObject = new Fixture();
            var wrapper = (ICommandWrapper)attribute;
            wrapper.Wrap(wrapper.Wrap(new EmptyTestCommand(test))).Execute(context);

            return File.ReadAllText(Directory.GetFiles(folder, "*.cs").Single());
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    private sealed class Fixture
    {
        public bool Fails(int x)
        {
            return x <= 5;
        }

        public void CannotGenerate(int first, [From<BrokenStrategy>] int second)
        {
        }
    }

    private sealed class BrokenStrategy : IStrategyProvider<int>
    {
        public Strategy<int> Create()
        {
            return Strategy.Integers<int>(0, 10).Select(static int (_) => throw new InvalidOperationException("broken strategy"));
        }
    }
}
