// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

namespace Conjecture.Internal;

/// <summary>The settings an attribute sets itself. <see langword="null"/> means not set, so the next level decides.</summary>
internal sealed class SettingsOverrides
{
    internal int? MaxExamples { get; set; }

    internal int? DurationSeconds { get; set; }

    internal int? TimeLimitSeconds { get; set; }

    internal ulong? Seed { get; set; }

    internal bool? SaveExamples { get; set; }

    internal string? ExamplesPath { get; set; }

    internal int? DeadlineMilliseconds { get; set; }

    internal int? MemoryLimitMegabytes { get; set; }

    internal int? MaxUnsatisfiedRatio { get; set; }

    internal bool? UseTargeting { get; set; }

    internal double? TargetingProportion { get; set; }

    internal bool? ExplainFailures { get; set; }

    internal bool? ReportMultipleBugs { get; set; }

    internal bool? UseCodeConstants { get; set; }

    internal bool? ExportReproduction { get; set; }

    internal string? ReproductionPath { get; set; }

    internal ConjectureSettings Apply(ConjectureSettings baseline)
    {
        return baseline with
        {
            MaxExamples = MaxExamples ?? baseline.MaxExamples,
            Duration = DurationSeconds is { } seconds ? ToTime(seconds, TimeSpan.TicksPerSecond, nameof(DurationSeconds)) : baseline.Duration,
            TimeLimit = TimeLimitSeconds is { } limit ? ToTime(limit, TimeSpan.TicksPerSecond, nameof(TimeLimitSeconds)) : baseline.TimeLimit,
            Seed = Seed ?? baseline.Seed,
            SaveExamples = SaveExamples ?? baseline.SaveExamples,
            ExamplesPath = ExamplesPath ?? baseline.ExamplesPath,
            Deadline = DeadlineMilliseconds is { } deadlineMs ? ToTime(deadlineMs, TimeSpan.TicksPerMillisecond, nameof(DeadlineMilliseconds)) : baseline.Deadline,
            MemoryLimitMegabytes = MemoryLimitMegabytes is { } megabytes ? ToLimit(megabytes, nameof(MemoryLimitMegabytes)) : baseline.MemoryLimitMegabytes,
            MaxUnsatisfiedRatio = MaxUnsatisfiedRatio ?? baseline.MaxUnsatisfiedRatio,
            UseTargeting = UseTargeting ?? baseline.UseTargeting,
            TargetingProportion = TargetingProportion ?? baseline.TargetingProportion,
            ExplainFailures = ExplainFailures ?? baseline.ExplainFailures,
            ReportMultipleBugs = ReportMultipleBugs ?? baseline.ReportMultipleBugs,
            UseCodeConstants = UseCodeConstants ?? baseline.UseCodeConstants,
            ExportReproduction = ExportReproduction ?? baseline.ExportReproduction,
            ReproductionPath = ReproductionPath ?? baseline.ReproductionPath,
        };
    }

    private static TimeSpan? ToTime(int value, long ticksPerUnit, string setting)
    {
        return ToLimit(value, setting) is { } limit ? TimeSpan.FromTicks(limit * ticksPerUnit) : null;
    }

    private static int? ToLimit(int value, string setting)
    {
        return value switch
        {
            < 0 => throw new ArgumentOutOfRangeException(setting, value, "Must be 0 or more."),
            0 => null,
            _ => value,
        };
    }
}