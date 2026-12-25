// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

// Derived from the Python Hypothesis library.
// Original copyright: Copyright (c) 2013-present, David R. MacIver and contributors.

using Conjecture.Core.Internal;

namespace Conjecture.Core;

/// <summary>Default settings for all <c>[Property]</c> tests in the assembly. A value on a test's own attribute wins.</summary>
[AttributeUsage(AttributeTargets.Assembly, AllowMultiple = false)]
public sealed class ConjectureSettingsAttribute : Attribute
{
    private readonly SettingsOverrides overrides = new();

    /// <summary>Maximum number of examples to generate. Defaults to 100.</summary>
    public int MaxExamples
    {
        get => overrides.MaxExamples ?? 100;
        init => overrides.MaxExamples = value;
    }

    /// <summary>Fixed seed for every property test. When not set, each run uses a random seed.</summary>
    public ulong Seed
    {
        get => overrides.Seed ?? 0UL;
        init => overrides.Seed = value;
    }

    /// <summary>Whether to use the example database. Defaults to <see langword="true"/>.</summary>
    public bool Database
    {
        get => overrides.Database ?? true;
        init => overrides.Database = value;
    }

    /// <summary>Path to the example database directory. Defaults to <c>.conjecture/examples/</c>.</summary>
    public string DatabasePath
    {
        get => overrides.DatabasePath ?? ".conjecture/examples/";
        init => overrides.DatabasePath = value;
    }

    /// <summary>Deadline for each test run in milliseconds. 0 means no deadline.</summary>
    public int DeadlineMs
    {
        get => overrides.DeadlineMs ?? 0;
        init => overrides.DeadlineMs = value;
    }

    /// <summary>Maximum number of times a strategy may reject a value. Defaults to 5.</summary>
    public int MaxStrategyRejections
    {
        get => overrides.MaxStrategyRejections ?? 5;
        init => overrides.MaxStrategyRejections = value;
    }

    /// <summary>Maximum ratio of unsatisfied assumptions. Defaults to 200.</summary>
    public int MaxUnsatisfiedRatio
    {
        get => overrides.MaxUnsatisfiedRatio ?? 200;
        init => overrides.MaxUnsatisfiedRatio = value;
    }

    /// <summary>Whether to run a targeting phase after generation. Defaults to <see langword="true"/>.</summary>
    public bool Targeting
    {
        get => overrides.Targeting ?? true;
        init => overrides.Targeting = value;
    }

    /// <summary>Fraction of <see cref="MaxExamples"/> allocated to the targeting phase. Defaults to 0.5.</summary>
    public double TargetingProportion
    {
        get => overrides.TargetingProportion ?? 0.5;
        init => overrides.TargetingProportion = value;
    }

    /// <summary>Whether to export a reproduction file on test failure. Defaults to <see langword="false"/>.</summary>
    public bool ExportReproductionOnFailure
    {
        get => overrides.ExportReproductionOnFailure ?? false;
        init => overrides.ExportReproductionOnFailure = value;
    }

    /// <summary>Output path for exported reproduction files. Defaults to <c>.conjecture/repros/</c>.</summary>
    public string ReproductionOutputPath
    {
        get => overrides.ReproductionOutputPath ?? ".conjecture/repros/";
        init => overrides.ReproductionOutputPath = value;
    }

    /// <summary>Returns a <see cref="ConjectureSettings"/> with explicitly-set values overriding <paramref name="baseline"/>.</summary>
    public ConjectureSettings Apply(ConjectureSettings baseline)
    {
        return overrides.Apply(baseline);
    }
}
