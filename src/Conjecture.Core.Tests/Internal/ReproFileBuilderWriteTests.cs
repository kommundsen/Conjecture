// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.IO;
using System.Reflection;

using Conjecture.Core;
using Conjecture.Core.Internal;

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
        string tempDir = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
        Directory.CreateDirectory(tempDir);
        try
        {
            ConjectureSettings settings = new()
            {
                MaxExamples = 50,
                Seed = 1UL,
            };
            ParameterInfo[] parameters = Params(nameof(IntProperty));

            TestRunResult result = await TestRunner.Run(settings, data =>
            {
                object[] args = SharedParameterStrategyResolver.Resolve(parameters, data);
                if ((int)args[0] > 5)
                {
                    throw new Exception("fail");
                }
            });

            Assert.False(result.Passed);

            ConjectureData replay = ConjectureData.ForRecord(result.Counterexample!);
            object[] shrunkArgs = SharedParameterStrategyResolver.Resolve(parameters, replay);
            ReproContext context = BuildContext(result, parameters, shrunkArgs);

            ReproFileBuilder.WriteToFile(context, tempDir);

            string[] files = Directory.GetFiles(tempDir, "*.cs");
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
        string tempDir = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
        Directory.CreateDirectory(tempDir);
        try
        {
            ConjectureSettings settings = new()
            {
                MaxExamples = 50,
                Seed = 0xABCDUL,
            };
            ParameterInfo[] parameters = Params(nameof(IntProperty));

            TestRunResult result = await TestRunner.Run(settings, data =>
            {
                object[] args = SharedParameterStrategyResolver.Resolve(parameters, data);
                if ((int)args[0] > 5)
                {
                    throw new Exception("fail");
                }
            });

            Assert.False(result.Passed);

            ConjectureData replay = ConjectureData.ForRecord(result.Counterexample!);
            object[] shrunkArgs = SharedParameterStrategyResolver.Resolve(parameters, replay);
            ReproContext context = BuildContext(result, parameters, shrunkArgs);

            ReproFileBuilder.WriteToFile(context, tempDir);

            string[] files = Directory.GetFiles(tempDir, "*.cs");
            Assert.True(files.Length > 0, "Expected at least one .cs repro file.");
            string fileContents = File.ReadAllText(files[0]);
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
        ParameterInfo[] parameters = Params(nameof(IntProperty));

        TestRunResult result = await TestRunner.Run(settings, data =>
        {
            object[] args = SharedParameterStrategyResolver.Resolve(parameters, data);
            if ((int)args[0] > 5)
            {
                throw new Exception("fail");
            }
        });

        Assert.False(result.Passed);

        // Create a file where the output directory is expected; this causes an IOException.
        string collisionPath = Path.Combine(Path.GetTempPath(), Path.GetRandomFileName());
        File.WriteAllText(collisionPath, "I am a file, not a directory");
        try
        {
            ConjectureData replay = ConjectureData.ForRecord(result.Counterexample!);
            object[] shrunkArgs = SharedParameterStrategyResolver.Resolve(parameters, replay);
            ReproContext context = BuildContext(result, parameters, shrunkArgs);

            Exception? thrown = Record.Exception(() => ReproFileBuilder.WriteToFile(context, collisionPath));

            Assert.Null(thrown);
        }
        finally
        {
            File.Delete(collisionPath);
        }
    }
}