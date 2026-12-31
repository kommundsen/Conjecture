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
        Assert.Equal(new ConjectureSettings { Logger = NullLogger.Instance }, Resolve(null, new()));
        Assert.Equal(new ConjectureSettings { Logger = NullLogger.Instance }, Resolve(new(), new()));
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
            DurationSeconds = 60,
            TimeLimitSeconds = 90,
            Seed = 42,
            SaveExamples = false,
            ExamplesPath = "db/",
            DeadlineMilliseconds = 250,
            MemoryLimitMegabytes = 64,
            MaxUnsatisfiedRatio = 11,
            UseTargeting = false,
            TargetingProportion = 0.25,
            UseCodeConstants = false,
            ReportMultipleBugs = false,
            ExplainFailures = false,
            ExportReproduction = true,
            ReproductionPath = "repros/",
        };

        ConjectureSettings expected = new()
        {
            MaxExamples = 7,
            Duration = TimeSpan.FromMinutes(1),
            TimeLimit = TimeSpan.FromSeconds(90),
            Seed = 42,
            SaveExamples = false,
            ExamplesPath = "db/",
            Deadline = TimeSpan.FromMilliseconds(250),
            MemoryLimitMegabytes = 64,
            MaxUnsatisfiedRatio = 11,
            UseTargeting = false,
            TargetingProportion = 0.25,
            UseCodeConstants = false,
            ReportMultipleBugs = false,
            ExplainFailures = false,
            ExportReproduction = true,
            ReproductionPath = "repros/",
            Logger = NullLogger.Instance,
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
            MemoryLimitMegabytes = 64,
        };

        var result = Resolve(assemblyLevel, new() { MaxExamples = 100, Seed = 0, SaveExamples = true, DeadlineMilliseconds = 0, MemoryLimitMegabytes = 0 });

        Assert.Equal(new ConjectureSettings { Seed = 0, Logger = NullLogger.Instance }, result);
    }

    [Fact]
    public void Resolve_KeepsLogger()
    {
        var logger = TestOutputLogger.FromWriteLine(_ => { });

        Assert.Same(logger, SettingsResolver.Resolve(new ConjectureSettingsAttribute(), new(), logger).Logger);
    }

    [Fact]
    public void Resolve_DurationOfZeroOnTheTest_TurnsOffTheAssemblyLevel()
    {
        Assert.Null(Resolve(new() { DurationSeconds = 60 }, new() { DurationSeconds = 0 }).Duration);
    }

    [Fact]
    public void Resolve_TimeLimitOfZeroOnTheTest_TurnsOffTheAssemblyLevel()
    {
        Assert.Null(Resolve(new() { TimeLimitSeconds = 60 }, new() { TimeLimitSeconds = 0 }).TimeLimit);
    }

    [Fact]
    public void Resolve_NegativeLimitOnAnAttribute_Throws()
    {
        AssertRejected("DurationSeconds", new() { DurationSeconds = -1 }, new() { DurationSeconds = -1 });
        AssertRejected("TimeLimitSeconds", new() { TimeLimitSeconds = -1 }, new() { TimeLimitSeconds = -1 });
        AssertRejected("DeadlineMilliseconds", new() { DeadlineMilliseconds = -1 }, new() { DeadlineMilliseconds = -1 });
        AssertRejected("MemoryLimitMegabytes", new() { MemoryLimitMegabytes = -1 }, new() { MemoryLimitMegabytes = -1 });

        static void AssertRejected(string setting, ConjectureSettingsAttribute assemblyLevel, SettingsOverrides testLevel)
        {
            foreach (var resolve in new Action[] { () => Resolve(assemblyLevel, new()), () => Resolve(null, testLevel) })
            {
                var error = Assert.Throws<ArgumentOutOfRangeException>(setting, resolve);
                Assert.StartsWith("Must be 0 or more.", error.Message);
            }
        }
    }

    [Fact]
    public void WithDuration_VariableIsSet_TurnsOffTheTimeLimit()
    {
        ConjectureSettings settings = new() { TimeLimit = TimeSpan.FromSeconds(5) };

        Assert.Null(SettingsResolver.WithDuration(settings, "60").TimeLimit);
        Assert.Equal(TimeSpan.FromSeconds(5), SettingsResolver.WithDuration(settings, null).TimeLimit);
    }

    [Fact]
    public void WithDuration_VariableIsSet_WinsOverTheSettings()
    {
        ConjectureSettings settings = new() { Duration = TimeSpan.FromSeconds(5) };

        Assert.Equal(TimeSpan.FromMinutes(1), SettingsResolver.WithDuration(settings, "60").Duration);
        Assert.Equal(TimeSpan.FromSeconds(5), SettingsResolver.WithDuration(settings, null).Duration);
        Assert.Equal(TimeSpan.FromSeconds(5), SettingsResolver.WithDuration(settings, "").Duration);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("-1")]
    [InlineData("1.5")]
    [InlineData("1m")]
    [InlineData("99999999999")]
    public void WithDuration_VariableIsNoNumberOfSeconds_Throws(string variable)
    {
        var error = Assert.Throws<ConjectureException>(() => SettingsResolver.WithDuration(new(), variable));
        Assert.Contains($"CONJECTURE_DURATION_SECONDS is \"{variable}\"", error.Message);
    }

    [Fact]
    public void Resolve_WithoutATestAttribute_WritesToTheTestUnlessToldOtherwise()
    {
        Assert.IsType<TestOutputLogger>(SettingsResolver.Resolve(null, typeof(SettingsResolverTests).Assembly).Logger);
        Assert.IsType<TestOutputLogger>(SettingsResolver.Resolve(new ConjectureSettings()).Logger);
        Assert.Same(NullLogger.Instance, SettingsResolver.Resolve(new ConjectureSettings { Logger = NullLogger.Instance }).Logger);
    }

    [Fact]
    public async Task Resolve_InsideAnotherProperty_WritesNothing()
    {
        List<object> loggers = [];

        await Property.ForAll(
            Strategy.Booleans(), _ => loggers.Add(SettingsResolver.Resolve(new ConjectureSettings()).Logger), new() { MaxExamples = 3, SaveExamples = false });

        Assert.All(loggers, static logger => Assert.Same(NullLogger.Instance, logger));
        Assert.NotEmpty(loggers);
    }
}