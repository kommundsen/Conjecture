// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Reflection;

using Conjecture;
using Conjecture.Internal;

using Microsoft.VisualStudio.TestTools.UnitTesting;


namespace Conjecture.MSTest.Tests;

[TestClass]
public class ReproExportIntegrationTests
{
#pragma warning disable IDE0060
    private static void IntProperty(int x) { }
#pragma warning restore IDE0060

    private static ParameterInfo[] Params(string methodName)
    {
        return typeof(ReproExportIntegrationTests)
            .GetMethod(methodName, BindingFlags.NonPublic | BindingFlags.Static)!
            .GetParameters();
    }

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
    public async Task ExportReproductionTrue_FailingProperty_WritesCsFile()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
        Directory.CreateDirectory(tempDir);
        try
        {
            ConjectureSettings settings = new()
            {
                MaxExamples = 50,
                Seed = 1UL,
                ExportReproduction = true,
                ReproductionPath = tempDir,
            };
            var parameters = Params(nameof(IntProperty));

            var result = await TestRunner.Run(settings, data =>
            {
                var args = SharedParameterStrategyResolver.Resolve(parameters, data);
                if ((int)args[0] > 5) { throw new Exception("fail"); }
            });

            Assert.IsFalse(result.Passed);

            var replay = ConjectureData.ForRecord(result.Counterexample!);
            var shrunkArgs = SharedParameterStrategyResolver.Resolve(parameters, replay);
            IEnumerable<(string Name, object? Value, Type Type)> paramTuples =
                parameters.Select((p, i) => (p.Name!, (object?)shrunkArgs[i], p.ParameterType));
            ReproContext context = new(
                nameof(ReproExportIntegrationTests),
                nameof(IntProperty),
                false,
                paramTuples,
                result.Seed!.Value,
                result.ExampleCount,
                result.ShrinkCount,
                TestFramework.MSTest,
                DateTimeOffset.UtcNow);

            ReproFileBuilder.WriteToFile(context, settings.ReproductionPath);
            var files = Directory.GetFiles(tempDir, "*.cs");
            Assert.IsTrue(files.Length > 0);
        }
        finally
        {
            Directory.Delete(tempDir, true);
        }
    }
}
