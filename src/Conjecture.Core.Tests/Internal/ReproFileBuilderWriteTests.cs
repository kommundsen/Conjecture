// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.IO;
using System.Reflection;

using Conjecture;
using Conjecture.Internal;

using Xunit;

namespace Conjecture.Core.Tests.Internal;

/// <summary>Tests that exported reproductions are written to disk.</summary>
public class ReproFileBuilderWriteTests
{
#pragma warning disable IDE0060
    private static void IntProperty(int x) { }
#pragma warning restore IDE0060

    private static ParameterInfo[] Params(string methodName)
    {
        return typeof(ReproFileBuilderWriteTests)
            .GetMethod(methodName, BindingFlags.NonPublic | BindingFlags.Static)!
            .GetParameters();
    }

    private static ReproContext BuildContext(
        TestRunResult result,
        ParameterInfo[] parameters,
        object[] shrunkArgs)
    {
        IEnumerable<(string Name, object? Value, Type Type)> paramTuples =
            parameters.Select((p, i) => (p.Name!, (object?)shrunkArgs[i], p.ParameterType));

        return new ReproContext(
            nameof(ReproFileBuilderWriteTests),
            nameof(IntProperty),
            false,
            paramTuples,
            result.Seed!.Value,
            result.ExampleCount,
            result.ShrinkCount,
            TestFramework.Xunit,
            DateTimeOffset.UtcNow);
    }

    [Fact]
    public async Task WriteToFile_FailingProperty_CreatesFileInOutputPath()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
        Directory.CreateDirectory(tempDir);
        try
        {
            ConjectureSettings settings = new()
            {
                MaxExamples = 50,
                Seed = 1UL,
            };
            var parameters = Params(nameof(IntProperty));

            var result = await TestRunner.Run(settings, data =>
            {
                var args = SharedParameterStrategyResolver.Resolve(parameters, data);
                if ((int)args[0] > 5)
                {
                    throw new Exception("fail");
                }
            });

            Assert.False(result.Passed);

            var replay = ConjectureData.ForRecord(result.Counterexample!);
            var shrunkArgs = SharedParameterStrategyResolver.Resolve(parameters, replay);
            var context = BuildContext(result, parameters, shrunkArgs);

            ReproFileBuilder.WriteToFile(context, tempDir);

            var files = Directory.GetFiles(tempDir, "*.cs");
            Assert.True(files.Length > 0, $"Expected at least one .cs file in {tempDir} but found none.");
        }
        finally
        {
            Directory.Delete(tempDir, true);
        }
    }

    [Fact]
    public async Task WriteToFile_WithSeedAndParams_FileContainsSeedAndParameterValues()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
        Directory.CreateDirectory(tempDir);
        try
        {
            ConjectureSettings settings = new()
            {
                MaxExamples = 50,
                Seed = 0xABCDUL,
            };
            var parameters = Params(nameof(IntProperty));

            var result = await TestRunner.Run(settings, data =>
            {
                var args = SharedParameterStrategyResolver.Resolve(parameters, data);
                if ((int)args[0] > 5)
                {
                    throw new Exception("fail");
                }
            });

            Assert.False(result.Passed);

            var replay = ConjectureData.ForRecord(result.Counterexample!);
            var shrunkArgs = SharedParameterStrategyResolver.Resolve(parameters, replay);
            var context = BuildContext(result, parameters, shrunkArgs);

            ReproFileBuilder.WriteToFile(context, tempDir);

            var files = Directory.GetFiles(tempDir, "*.cs");
            Assert.True(files.Length > 0, "Expected at least one .cs repro file.");
            var fileContents = File.ReadAllText(files[0]);
            Assert.Contains("0xABCD", fileContents);
            Assert.Contains("int x", fileContents);
        }
        finally
        {
            Directory.Delete(tempDir, true);
        }
    }

    [Fact]
    public async Task WriteToFile_IoFailure_DoesNotThrow()
    {
        // WriteToFile must swallow IO exceptions rather than propagating them,
        // so a bad output path never masks the original property failure.
        ConjectureSettings settings = new()
        {
            MaxExamples = 50,
            Seed = 1UL,
        };
        var parameters = Params(nameof(IntProperty));

        var result = await TestRunner.Run(settings, data =>
        {
            var args = SharedParameterStrategyResolver.Resolve(parameters, data);
            if ((int)args[0] > 5)
            {
                throw new Exception("fail");
            }
        });

        Assert.False(result.Passed);

        // Create a file where the output directory is expected; this causes an IOException.
        var collisionPath = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
        File.WriteAllText(collisionPath, "I am a file, not a directory");
        try
        {
            var replay = ConjectureData.ForRecord(result.Counterexample!);
            var shrunkArgs = SharedParameterStrategyResolver.Resolve(parameters, replay);
            var context = BuildContext(result, parameters, shrunkArgs);

            var thrown = Record.Exception(() => ReproFileBuilder.WriteToFile(context, collisionPath));

            Assert.Null(thrown);
        }
        finally
        {
            File.Delete(collisionPath);
        }
    }

    [Fact]
    public void Build_ExampleFromDatabase_NamesNoSeed()
    {
        ReproContext context = new(
            nameof(ReproFileBuilderWriteTests),
            nameof(IntProperty),
            false,
            [("x", 6, typeof(int))],
            Seed: null,
            1,
            0,
            TestFramework.Xunit,
            DateTimeOffset.UtcNow);

        var file = ReproFileBuilder.Build(context);

        Assert.Contains("// Seed: none", file);
        Assert.DoesNotContain("PropertyTest(", file);
        Assert.Contains("[Fact]", file);
    }
}