// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using Conjecture.Internal;

using Microsoft.Extensions.Logging.Abstractions;

namespace Conjecture.Core.Tests.Internal;

public class SettingsResolverTests
{
    private static ConjectureSettings Resolve(ConjectureSettingsAttribute? assemblyLevel, SettingsOverrides testLevel)
    {
        return SettingsResolver.Resolve(assemblyLevel, testLevel, NullLogger.Instance);
    }

    [Fact]
    public void Resolve_NothingSet_ReturnsDefaults()
    {
        Assert.Equal(new ConjectureSettings(), Resolve(null, new()));
        Assert.Equal(new ConjectureSettings(), Resolve(new(), new()));
    }

    [Fact]
    public void Resolve_ForAMethod_SetsTheTestNames()
    {
        var method = typeof(SettingsResolverTests).GetMethod(nameof(Resolve_ForAMethod_SetsTheTestNames))!;

        var settings = SettingsResolver.Resolve(method, new(), NullLogger.Instance);

        Assert.Equal(nameof(Resolve_ForAMethod_SetsTheTestNames), settings.TestName);
        Assert.Equal(typeof(SettingsResolverTests).FullName, settings.TestClassName);
    }

    [Fact]
    public void Resolve_AssemblyLevelSet_WinsOverDefaults()
    {
        ConjectureSettingsAttribute assemblyLevel = new()
        {
            MaxExamples = 7,
            Seed = 42,
            SaveExamples = false,
            ExamplesPath = "db/",
            DeadlineMilliseconds = 250,
            MaxUnsatisfiedRatio = 11,
            UseTargeting = false,
            TargetingProportion = 0.25,
            UseCodeConstants = false,
            ExplainFailures = false,
            ExportReproduction = true,
            ReproductionPath = "repros/",
        };

        ConjectureSettings expected = new()
        {
            MaxExamples = 7,
            Seed = 42,
            SaveExamples = false,
            ExamplesPath = "db/",
            Deadline = TimeSpan.FromMilliseconds(250),
            MaxUnsatisfiedRatio = 11,
            UseTargeting = false,
            TargetingProportion = 0.25,
            UseCodeConstants = false,
            ExplainFailures = false,
            ExportReproduction = true,
            ReproductionPath = "repros/",
        };
        Assert.Equal(expected, Resolve(assemblyLevel, new()));
    }

    [Fact]
    public void Resolve_TestLevelSet_WinsOverAssemblyLevel()
    {
        ConjectureSettingsAttribute assemblyLevel = new() { MaxExamples = 7, UseTargeting = false };

        var result = Resolve(assemblyLevel, new() { MaxExamples = 3 });

        Assert.Equal(3, result.MaxExamples);
        Assert.False(result.UseTargeting);
    }

    [Fact]
    public void Resolve_TestLevelSetToDefaultValues_StillWinsOverAssemblyLevel()
    {
        ConjectureSettingsAttribute assemblyLevel = new()
        {
            MaxExamples = 7,
            Seed = 42,
            SaveExamples = false,
            DeadlineMilliseconds = 250,
        };

        var result = Resolve(assemblyLevel, new() { MaxExamples = 100, Seed = 0, SaveExamples = true, DeadlineMilliseconds = 0 });

        Assert.Equal(new ConjectureSettings { Seed = 0 }, result);
    }

    [Fact]
    public void Resolve_KeepsLogger()
    {
        var logger = TestOutputLogger.FromWriteLine(_ => { });

        Assert.Same(logger, SettingsResolver.Resolve(new ConjectureSettingsAttribute(), new(), logger).Logger);
    }
}
