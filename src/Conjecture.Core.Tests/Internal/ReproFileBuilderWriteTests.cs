// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.IO;
using System.Reflection;

using Conjecture;
using Conjecture.Internal;

using Microsoft.Extensions.Logging;

using Xunit;

#pragma warning disable IDE0060 // Properties must have a parameter.

namespace Conjecture.Core.Tests.Internal;

/// <summary>Tests that exported reproductions are written to disk.</summary>
public sealed class ReproFileBuilderWriteTests : IDisposable
{
    private readonly string folder = Directory.CreateTempSubdirectory("conjecture").FullName;

    [Fact]
    public async Task Export_FailingProperty_WritesSeedAndValues()
    {
        var file = await Export(nameof(Fixture.Fails));

        Assert.Contains("// Seed: 0xABCD", file);
        Assert.Contains("        int x = 6;", file);
        Assert.Contains("        new Fixture().Fails(x);", file);
    }

    [Fact]
    public async Task Export_InvariantFails_WritesTheSteps()
    {
        var file = await Export(nameof(Fixture.RunsMachine));

        var comment = file[file.IndexOf("//" + Environment.NewLine, StringComparison.Ordinal)..];
        Assert.Equal("""
            //
            // Fixture.RunsMachine failed while its arguments were generated, so no test can call it with them.
            // To repeat the failure, use [PropertyTest(Seed = 0xABCD)] on it.
            //
            //   before = 0
            //   run = 2 steps
            //     [0] "add" → state=1
            //    ✗[1] "add" → state=2
            //
            // System.InvalidOperationException: too many
            // in two lines

            """.ReplaceLineEndings(), comment);
        Assert.All(File.ReadLines(Directory.GetFiles(folder).Single()), static line => Assert.StartsWith("//", line));
    }

    [Fact]
    public async Task Export_NotAskedFor_WritesNothing()
    {
        var method = typeof(Fixture).GetMethod(nameof(Fixture.Fails))!;
        ConjectureSettings settings = new() { ReproductionPath = folder };

        ReproFileBuilder.Export(await Run(method), settings, typeof(Fixture), method, TestFramework.Xunit);

        Assert.Empty(Directory.GetFiles(folder));
    }

    [Fact]
    public async Task Export_RelativePath_StartsAtTheProjectFolder()
    {
        var name = $".repros-{Guid.NewGuid():N}";
        var projectFolder = ExampleLocator.FindProjectFolder(typeof(Fixture).Assembly.Location);
        var method = typeof(Fixture).GetMethod(nameof(Fixture.Fails))!;
        try
        {
            ReproFileBuilder.Export(
                await Run(method), new() { ExportReproduction = true, ReproductionPath = name }, typeof(Fixture), method, TestFramework.Xunit);

            Assert.True(File.Exists(Path.Combine(projectFolder, "Conjecture.Core.Tests.csproj")));
            Assert.Single(Directory.GetFiles(Path.Combine(projectFolder, name)));
        }
        finally
        {
            Directory.Delete(Path.Combine(projectFolder, name), recursive: true);
        }
    }

    [Fact]
    public async Task Export_CannotWrite_OnlyLogs()
    {
        // A file where the folder should be.
        var path = Path.Combine(folder, "file");
        await File.WriteAllTextAsync(path, "");
        var method = typeof(Fixture).GetMethod(nameof(Fixture.Fails))!;
        List<string> log = [];
        ConjectureSettings settings = new()
        {
            ExportReproduction = true,
            ReproductionPath = path,
            Logger = new TestOutputLogger(log.Add, LogLevel.Error),
        };

        ReproFileBuilder.Export(await Run(method), settings, typeof(Fixture), method, TestFramework.Xunit);

        Assert.Contains("Failed to write the reproduction file", Assert.Single(log));
    }

    [Fact]
    public void Build_ExampleFromDatabase_NamesNoSeed()
    {
        var file = Build(6);

        Assert.Contains("// Seed: none", file);
        Assert.DoesNotContain("PropertyTest(", file);
        Assert.Contains("[Fact]", file);
    }

    [Fact]
    public void Build_Values_WritesAFileThatCompiles()
    {
        var method = typeof(NeedsOutput).GetMethod(nameof(NeedsOutput.Ships))!;
        ReproContext context = new(
            typeof(NeedsOutput), method, [new Order([DayOfWeek.Friday], 1.5m)], Seed: 1, TestFramework.MSTest, DateTimeOffset.UnixEpoch);

        var file = ReproFileBuilder.Build(context);

        Assert.Equal("""
            using Conjecture.Core.Tests.Internal;
            using Microsoft.VisualStudio.TestTools.UnitTesting;
            using System;
            using System.IO;
            using System.Threading.Tasks;
            using static Conjecture.Core.Tests.Internal.ReproFileBuilderWriteTests;

            [TestClass]
            public class NeedsOutput_Ships_19700101000000
            {
                [TestMethod]
                public async Task Counterexample()
                {
                    Order order = new Order([DayOfWeek.Friday], 1.5m);
                    // TODO: pass what the constructor needs
                    await new NeedsOutput(default(TextWriter)!).Ships(order);
                }
            }

            """.ReplaceLineEndings(), file[file.IndexOf("using ", StringComparison.Ordinal)..]);
    }

    [Fact]
    public void Build_ValueThatCannotBeWritten_SaysSo()
    {
        var file = Build(new MemoryStream());

        Assert.Contains("        // TODO: make this value: System.IO.MemoryStream", file);
        Assert.Contains("        int x = default!;", file);
    }

    [Fact]
    public void Build_FailedValueFromDatabase_NamesNoSeed()
    {
        var file = Build(new FailedValue(static () => "<broken>"));

        Assert.DoesNotContain("PropertyTest(", file);
        Assert.Contains("run it again with the saved example", file);
    }

    public void Dispose()
    {
        Directory.Delete(folder, recursive: true);
    }

    private static string Build(object value)
    {
        return ReproFileBuilder.Build(new(
            typeof(Fixture), typeof(Fixture).GetMethod(nameof(Fixture.Fails))!, [value], Seed: null, TestFramework.Xunit, DateTimeOffset.UtcNow));
    }

    private static Task<TestRunResult> Run(MethodInfo method)
    {
        return TestRunner.RunAsync(
            new() { Seed = 0xABCD },
            data => TestCaseHelper.InvokeAsync(method, new Fixture(), SharedParameterStrategyResolver.Resolve(method.GetParameters(), data)));
    }

    private async Task<string> Export(string methodName)
    {
        var method = typeof(Fixture).GetMethod(methodName)!;
        ConjectureSettings settings = new() { ExportReproduction = true, ReproductionPath = folder };

        ReproFileBuilder.Export(await Run(method), settings, typeof(Fixture), method, TestFramework.Xunit);

        return await File.ReadAllTextAsync(Assert.Single(Directory.GetFiles(folder, $"Fixture_{methodName}_*.cs")));
    }

    private sealed class Fixture
    {
        public void Fails(int x)
        {
            Assert.InRange(x, int.MinValue, 5);
        }

        public void RunsMachine(int before, [From<Machine>] StateMachineRun<int> run)
        {
        }
    }

    internal sealed record Order(IReadOnlyList<DayOfWeek> Days, decimal Price);

    private sealed class Machine : IStateMachine<int, string>, IStrategyProvider<StateMachineRun<int>>
    {
        public Strategy<StateMachineRun<int>> Create()
        {
            return Strategy.StateMachineRuns(this);
        }

        public int InitialState()
        {
            return 0;
        }

        public IEnumerable<Strategy<string>> Commands(int state)
        {
            return [Strategy.Constant("add")];
        }

        public int RunCommand(int state, string command)
        {
            return state + 1;
        }

        public void Invariant(int state)
        {
            if (state >= 2)
            {
                throw new InvalidOperationException("too many\nin two lines");
            }
        }
    }
}

internal sealed class NeedsOutput(TextWriter output)
{
    public Task Ships(ReproFileBuilderWriteTests.Order order)
    {
        return output.WriteAsync($"{order}");
    }
}
