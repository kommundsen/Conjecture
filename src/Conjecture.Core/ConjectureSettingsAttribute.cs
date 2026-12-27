// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

// Derived from the Python Hypothesis library.
// Original copyright: Copyright (c) 2013-present, David R. MacIver and contributors.

using Conjecture.Internal;

namespace Conjecture;

/// <summary>
/// Default settings for all <c>[PropertyTest]</c> tests and <see cref="Property"/><c>.ForAll</c> calls in the assembly.
/// A value on a test's own attribute wins, and so do settings passed to <c>ForAll</c>.
/// </summary>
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
    public bool SaveExamples
    {
        get => overrides.SaveExamples ?? true;
        init => overrides.SaveExamples = value;
    }

    /// <summary>Folder for the example database. A relative path starts at the project folder of the tests. By default, <see langword="null"/>, each example is next to the source file of its test.</summary>
    public string? ExamplesPath
    {
        get => overrides.ExamplesPath;
        init => overrides.ExamplesPath = value;
    }

    /// <summary>Deadline for each example in milliseconds. 0 means no deadline.</summary>
    public int DeadlineMilliseconds
    {
        get => overrides.DeadlineMilliseconds ?? 0;
        init => overrides.DeadlineMilliseconds = value;
    }

    /// <summary>Maximum ratio of unsatisfied assumptions. Defaults to 200.</summary>
    public int MaxUnsatisfiedRatio
    {
        get => overrides.MaxUnsatisfiedRatio ?? 200;
        init => overrides.MaxUnsatisfiedRatio = value;
    }

    /// <summary>Whether to run a targeting phase after generation. Defaults to <see langword="true"/>.</summary>
    public bool UseTargeting
    {
        get => overrides.UseTargeting ?? true;
        init => overrides.UseTargeting = value;
    }

    /// <summary>Fraction of <see cref="MaxExamples"/> allocated to the targeting phase. Defaults to 0.5.</summary>
    public double TargetingProportion
    {
        get => overrides.TargetingProportion ?? 0.5;
        init => overrides.TargetingProportion = value;
    }

    /// <summary>Whether to say in the failure message which other values fail. Runs a failing test up to a few hundred more times, for at most 2 seconds. Defaults to <see langword="true"/>.</summary>
    public bool ExplainFailures
    {
        get => overrides.ExplainFailures ?? true;
        init => overrides.ExplainFailures = value;
    }

    /// <summary>Whether to try the constants in the code that a test calls, such as 4096 for <c>if (size == 4096)</c>. Defaults to <see langword="true"/>.</summary>
    public bool UseCodeConstants
    {
        get => overrides.UseCodeConstants ?? true;
        init => overrides.UseCodeConstants = value;
    }

    /// <summary>Whether to export a reproduction file on test failure. Defaults to <see langword="false"/>.</summary>
    public bool ExportReproduction
    {
        get => overrides.ExportReproduction ?? false;
        init => overrides.ExportReproduction = value;
    }

    /// <summary>Output path for exported reproduction files. Defaults to <c>.conjecture/repros/</c>.</summary>
    public string ReproductionPath
    {
        get => overrides.ReproductionPath ?? ".conjecture/repros/";
        init => overrides.ReproductionPath = value;
    }

    /// <summary>Returns a <see cref="ConjectureSettings"/> with explicitly-set values overriding <paramref name="baseline"/>.</summary>
    internal ConjectureSettings Apply(ConjectureSettings baseline)
    {
        return overrides.Apply(baseline);
    }
}
