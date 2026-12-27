// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

// Derived from the Python Hypothesis library.
// Original copyright: Copyright (c) 2013-present, David R. MacIver and contributors.

using Conjecture.Internal;

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Conjecture;

/// <summary>Immutable configuration settings for a Conjecture property test.</summary>
public record ConjectureSettings
{
    /// <summary>Maximum number of examples to generate. Must be greater than 0. Defaults to 100.</summary>
    public int MaxExamples
    {
        get => field;
        init
        {
            if (value <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(MaxExamples), value, "Must be greater than 0.");
            }

            field = value;
        }
    } = 100;

    /// <summary>Optional fixed seed for the PRNG. When <see langword="null"/> a random seed is used.</summary>
    public ulong? Seed { get; init; }

    /// <summary>Whether to use the example database. Defaults to <see langword="true"/>.</summary>
    public bool SaveExamples { get; init; } = true;

    /// <summary>Optional deadline for each example. When <see langword="null"/> no deadline is enforced.</summary>
    public TimeSpan? Deadline { get; init; }

    /// <summary>Maximum ratio of unsatisfied assumptions. Must be non-negative. Defaults to 200.</summary>
    public int MaxUnsatisfiedRatio
    {
        get => field;
        init => field = ValidateNonNegative(value, nameof(MaxUnsatisfiedRatio));
    } = 200;

    /// <summary>Whether to run a targeting phase after generation. Defaults to <see langword="true"/>.</summary>
    public bool UseTargeting { get; init; } = true;

    /// <summary>Fraction of <see cref="MaxExamples"/> budget allocated to the targeting phase. Must be in [0.0, 1.0). Defaults to 0.5.</summary>
    public double TargetingProportion
    {
        get => field;
        init
        {
            if (double.IsNaN(value) || value < 0.0 || value >= 1.0)
            {
                throw new ArgumentOutOfRangeException(nameof(TargetingProportion), value, "Must be in [0.0, 1.0).");
            }

            field = value;
        }
    } = 0.5;

    private static int ValidateNonNegative(int value, string paramName) =>
        value >= 0 ? value : throw new ArgumentOutOfRangeException(paramName, value, "Must be non-negative.");

    /// <summary>Folder for the example database. A relative path starts at the project folder of the tests. By default, <see langword="null"/>, each example is next to the source file of its test.</summary>
    public string? ExamplesPath { get; init; }

    /// <summary>Logger for structured test-run output. Defaults to <see cref="NullLogger.Instance"/>.</summary>
    public ILogger Logger { get; init; } = NullLogger.Instance;

    /// <summary>Whether to export a reproduction file on test failure. Defaults to <see langword="false"/>.</summary>
    public bool ExportReproduction { get; init; } = false;

    /// <summary>Output path for exported reproduction files. Defaults to <c>.conjecture/repros/</c>.</summary>
    public string ReproductionPath { get; init; } = ".conjecture/repros/";

    /// <summary>How long to look for a smaller failing example before reporting the smallest one so far.</summary>
    internal TimeSpan ShrinkTimeLimit { get; init; } = TimeSpan.FromMinutes(1);

    /// <summary>Prototype: says next to each argument of a failing example which other values fail.</summary>
    internal bool ExplainFailures { get; init; } = IsPrototypeOn("explain");

    /// <summary>Prototype: tries the constants in the code that the test calls.</summary>
    internal bool UseCodeConstants { get; init; } = IsPrototypeOn("constants");

    /// <summary>Prototype: logs what kinds of values a passing test got.</summary>
    internal bool ShowTested { get; init; } = IsPrototypeOn("tested");

    /// <summary>Prototype: how <c>atLeast</c> of a label is checked.</summary>
    internal LabelRule LabelRule { get; init; } = LabelRule.WhenBelow;

    /// <summary>The names of the arguments, for <see cref="ShowTested"/>.</summary>
    internal IReadOnlyList<string> TestParameters { get; init; } = [];

    internal TimeSpan ExplainTimeLimit { get; init; } = TimeSpan.FromSeconds(2);

    private static bool IsPrototypeOn(string name)
    {
        return Environment.GetEnvironmentVariable("CONJECTURE_PROTOTYPE")?.Split(',').Contains(name) == true;
    }

    /// <summary>Set by test framework adapters to populate the <c>test.name</c> tag on trace spans.</summary>
    internal string? TestName { get; init; }

    /// <summary>Set by test framework adapters to populate the <c>test.class.name</c> tag on trace spans.</summary>
    internal string? TestClassName { get; init; }
}