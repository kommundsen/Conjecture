// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

namespace Conjecture.Core.Internal;

/// <summary>The settings an attribute sets itself. <see langword="null"/> means not set, so the next level decides.</summary>
internal sealed class SettingsOverrides
{
    internal int? MaxExamples { get; set; }

    internal ulong? Seed { get; set; }

    internal bool? Database { get; set; }

    internal string? DatabasePath { get; set; }

    internal int? DeadlineMs { get; set; }

    internal int? MaxStrategyRejections { get; set; }

    internal int? MaxUnsatisfiedRatio { get; set; }

    internal bool? Targeting { get; set; }

    internal double? TargetingProportion { get; set; }

    internal bool? ExportReproductionOnFailure { get; set; }

    internal string? ReproductionOutputPath { get; set; }

    internal ConjectureSettings Apply(ConjectureSettings baseline)
    {
        return baseline with
        {
            MaxExamples = MaxExamples ?? baseline.MaxExamples,
            Seed = Seed ?? baseline.Seed,
            Database = Database ?? baseline.Database,
            DatabasePath = DatabasePath ?? baseline.DatabasePath,
            Deadline = DeadlineMs is { } deadlineMs ? ToDeadline(deadlineMs) : baseline.Deadline,
            MaxStrategyRejections = MaxStrategyRejections ?? baseline.MaxStrategyRejections,
            MaxUnsatisfiedRatio = MaxUnsatisfiedRatio ?? baseline.MaxUnsatisfiedRatio,
            Targeting = Targeting ?? baseline.Targeting,
            TargetingProportion = TargetingProportion ?? baseline.TargetingProportion,
            ExportReproductionOnFailure = ExportReproductionOnFailure ?? baseline.ExportReproductionOnFailure,
            ReproductionOutputPath = ReproductionOutputPath ?? baseline.ReproductionOutputPath,
        };
    }

    private static TimeSpan? ToDeadline(int milliseconds)
    {
        return milliseconds > 0 ? TimeSpan.FromMilliseconds(milliseconds) : null;
    }
}
