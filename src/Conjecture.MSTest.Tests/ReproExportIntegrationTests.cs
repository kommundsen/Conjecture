// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Reflection;

using Conjecture;

using Microsoft.VisualStudio.TestTools.UnitTesting;

#pragma warning disable IDE0060 // Properties must have a parameter.

namespace Conjecture.MSTest.Tests;

/// <summary>Runs failing properties through the adapter and reads the reproduction file.</summary>
[TestClass]
public class ReproExportIntegrationTests
{
    [TestMethod]
    public void PropertyTestAttribute_ExportReproduction_DefaultIsFalse()
    {
        PropertyTestAttribute attr = new();
        Assert.IsFalse(attr.ExportReproduction);
    }

    [TestMethod]
    public void PropertyTestAttribute_ReproductionPath_DefaultIsConjecturePath()
    {
        PropertyTestAttribute attr = new();
        Assert.AreEqual(".conjecture/repros/", attr.ReproductionPath);
    }

    [TestMethod]
    public async Task FailingProperty_WritesATestWithItsValues()
    {
        var file = await Export(nameof(Fixture.Fails));

        Assert.Contains("[TestMethod]", file);
        Assert.Contains("    int x = 6;", file);
        Assert.Contains("    new Fixture().Fails(x);", file);
    }

    [TestMethod]
    public async Task StrategyThrows_WritesTheValuesAsComments()
    {
        var file = await Export(nameof(Fixture.CannotGenerate));

        Assert.Contains("//   first = 0", file);
        Assert.Contains("//   second = <InvalidOperationException>", file);
        Assert.Contains("// System.InvalidOperationException: broken strategy", file);
        Assert.DoesNotContain("[TestMethod]", file);
    }

    private static async Task<string> Export(string methodName)
    {
        var folder = Directory.CreateTempSubdirectory("conjecture").FullName;
        try
        {
            PropertyTestAttribute attribute = new() { Seed = 1UL, ExportReproduction = true, ReproductionPath = folder };
            await attribute.ExecuteAsync(new FakeTestMethod(typeof(Fixture).GetMethod(methodName)!));
            return await File.ReadAllTextAsync(Directory.GetFiles(folder, "*.cs").Single());
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    private sealed class Fixture
    {
        public void Fails(int x)
        {
            Assert.IsLessThanOrEqualTo(5, x);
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

    private sealed class FakeTestMethod(MethodInfo method) : ITestMethod
    {
        public string TestMethodName => method.Name;
        public string TestClassName => nameof(Fixture);
        public Type ReturnType => method.ReturnType;
        public object?[]? Arguments => null;
        public ParameterInfo[] ParameterTypes => method.GetParameters();
        public MethodInfo MethodInfo => method;

        public Attribute[]? GetAllAttributes()
        {
            return [];
        }

        public TAttribute[] GetAttributes<TAttribute>()
            where TAttribute : Attribute
        {
            return [];
        }

        public Task<TestResult> InvokeAsync(object?[]? arguments)
        {
            try
            {
                method.Invoke(new Fixture(), arguments);
                return Task.FromResult(new TestResult { Outcome = UnitTestOutcome.Passed });
            }
            catch (TargetInvocationException ex)
            {
                return Task.FromResult(new TestResult { Outcome = UnitTestOutcome.Failed, TestFailureException = ex.InnerException });
            }
        }
    }
}
