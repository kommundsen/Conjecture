// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using Conjecture;
using Conjecture.Internal;

using Xunit;
using Xunit.Sdk;
using Xunit.v3;

#pragma warning disable xUnit1000, IDE0060 // Not public, so that xUnit doesn't run the fixture itself.

namespace Conjecture.Xunit.V3.Tests;

/// <summary>Runs failing properties through the adapter and reads the reproduction file.</summary>
public sealed class ReproExportIntegrationTests : IDisposable
{
    private const string Folder = ".conjecture/exported-reproductions";
    private static readonly string FullPath =
        Path.Combine(ExampleLocator.FindProjectFolder(typeof(ReproExportIntegrationTests).Assembly.Location), Folder);

    [Fact]
    public void PropertyTestAttribute_ExportReproduction_DefaultIsFalse()
    {
        PropertyTestAttribute attr = new();
        Assert.False(attr.ExportReproduction);
    }

    [Fact]
    public void PropertyTestAttribute_ReproductionPath_DefaultIsConjecturePath()
    {
        PropertyTestAttribute attr = new();
        Assert.Equal(".conjecture/repros/", attr.ReproductionPath);
    }

    [Fact]
    public async Task FailingProperty_WritesATestWithItsValues()
    {
        var file = await Export(nameof(Fixture.Fails));

        Assert.Contains("[Fact]", file);
        Assert.DoesNotContain("[PropertyTest", file);
        Assert.Contains("        int x = 6;", file);
        Assert.Contains("        Assert.True(new Fixture().Fails(x));", file);
    }

    [Fact]
    public async Task StrategyThrows_WritesTheValuesAsComments()
    {
        var file = await Export(nameof(Fixture.CannotGenerate));

        Assert.Contains("//   first = 0", file);
        Assert.Contains("//   second = <InvalidOperationException>", file);
        Assert.Contains("// System.InvalidOperationException: broken strategy", file);
        Assert.Contains("[PropertyTest(Seed = 0x1)]", file);
        Assert.DoesNotContain("[Fact]", file);
    }

    public void Dispose()
    {
        if (Directory.Exists(FullPath))
        {
            Directory.Delete(FullPath, recursive: true);
        }
    }

    private static async Task<string> Export(string methodName)
    {
        await TestCaseRunner.RunAsync(typeof(Fixture), methodName, new IgnoringMessageBus());
        return await File.ReadAllTextAsync(Assert.Single(Directory.GetFiles(FullPath, "*.cs")));
    }

    private sealed class Fixture
    {
        [PropertyTest(Seed = 1, ExportReproduction = true, ReproductionPath = Folder)]
        public bool Fails(int x)
        {
            return x <= 5;
        }

        [PropertyTest(Seed = 1, ExportReproduction = true, ReproductionPath = Folder)]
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

    private sealed class IgnoringMessageBus : IMessageBus
    {
        public bool QueueMessage(IMessageSinkMessage message)
        {
            return true;
        }

        public void Dispose() { }
    }
}
