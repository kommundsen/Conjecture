// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

// Derived from the Python Hypothesis library.
// Original copyright: Copyright (c) 2013-present, David R. MacIver and contributors.

using System.Reflection;

using Conjecture.Internal;

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Conjecture;

/// <summary>Immutable configuration settings for a Conjecture property test.</summary>
public sealed record ConjectureSettings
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

    /// <summary>
    /// How long to test. The usual run is repeated with new seeds until the time is up or an example fails. When <see langword="null"/>,
    /// the default, there is one run. The environment variable <c>CONJECTURE_DURATION_SECONDS</c> sets it for all tests, and wins
    /// over this value. Simplifying a failing example can take another minute.
    /// </summary>
    public TimeSpan? Duration
    {
        get => field;
        init
        {
            if (value <= TimeSpan.Zero)
            {
                throw new ArgumentOutOfRangeException(nameof(Duration), value, "Must be greater than 0.");
            }

            field = value;
        }
    }

    /// <summary>
    /// How long the whole test may take, together with shrinking. When the time is up, a test without a failure passes with the examples it
    /// has tested, at least one, and writes a warning. A test with a failure reports the smallest example so far. An example that already
    /// runs isn't stopped: set <see cref="Deadline"/> for that. When <see langword="null"/>, the default, there is no limit. The
    /// environment variable <c>CONJECTURE_DURATION_SECONDS</c> turns the limit off.
    /// </summary>
    public TimeSpan? TimeLimit
    {
        get => field;
        init
        {
            if (value <= TimeSpan.Zero)
            {
                throw new ArgumentOutOfRangeException(nameof(TimeLimit), value, "Must be greater than 0.");
            }

            field = value;
        }
    }

    /// <summary>Optional fixed seed for the PRNG. When <see langword="null"/> a random seed is used.</summary>
    public ulong? Seed { get; init; }

    /// <summary>Whether to use the example database. Defaults to <see langword="true"/>.</summary>
    public bool SaveExamples { get; init; } = true;

    /// <summary>
    /// Optional deadline for each example. One that takes longer is tried again, and fails the test if it is too slow both times or
    /// never ends. When <see langword="null"/> no deadline is enforced.
    /// </summary>
    public TimeSpan? Deadline
    {
        get => field;
        init
        {
            if (value <= TimeSpan.Zero)
            {
                throw new ArgumentOutOfRangeException(nameof(Deadline), value, "Must be greater than 0.");
            }

            field = value;
        }
    }

    /// <summary>
    /// How much memory an example may allocate in megabytes. Memory that is freed again counts too, and memory outside of .NET doesn't.
    /// When <see langword="null"/>, the default, there is no limit.
    /// </summary>
    public int? MemoryLimitMegabytes
    {
        get => field;
        init
        {
            if (value <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(MemoryLimitMegabytes), value, "Must be greater than 0.");
            }

            field = value;
        }
    }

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

    private static int ValidateNonNegative(int value, string paramName)
    {
        return value >= 0 ? value : throw new ArgumentOutOfRangeException(paramName, value, "Must be non-negative.");
    }

    /// <summary>Folder for the example database. A relative path starts at the project folder of the tests. By default, <see langword="null"/>, each example is next to the source file of its test.</summary>
    public string? ExamplesPath { get; init; }

    /// <summary>
    /// Logger for structured test-run output. By default, the methods of <see cref="Property"/> write to the output of the test that xUnit v3,
    /// NUnit or MSTest runs. Set <see cref="NullLogger.Instance"/> to write nothing.
    /// </summary>
    public ILogger Logger
    {
        get => ChosenLogger ?? NullLogger.Instance;
        init => ChosenLogger = value;
    }

    /// <summary>The logger that someone set, or <see langword="null"/>.</summary>
    internal ILogger? ChosenLogger { get; private init; }

    /// <summary>Whether to say in the failure message which other values fail. Runs a failing test up to a few hundred more times, for at most 2 seconds. Defaults to <see langword="true"/>.</summary>
    public bool ExplainFailures { get; init; } = true;

    /// <summary>Whether to look for other bugs after the first failing example, and report up to 5 different failures. A failing test then runs its other examples too, for at most 5 seconds. Defaults to <see langword="true"/>.</summary>
    public bool ReportMultipleBugs { get; init; } = true;

    /// <summary>Whether to try the constants in the code that a test calls, such as 4096 for <c>if (size == 4096)</c>. Defaults to <see langword="true"/>.</summary>
    public bool UseCodeConstants { get; init; } = true;

    /// <summary>Whether to export a reproduction file on test failure. Defaults to <see langword="false"/>.</summary>
    public bool ExportReproduction { get; init; } = false;

    /// <summary>
    /// Folder for exported reproduction files. A relative path starts at the project folder of the tests. The project also compiles the files,
    /// unless a folder in the path starts with a dot. Defaults to <c>.conjecture/repros/</c>.
    /// </summary>
    public string ReproductionPath { get; init; } = ".conjecture/repros/";

    /// <summary>How long to look for a smaller failing example before reporting the smallest one so far.</summary>
    internal TimeSpan ShrinkTimeLimit { get; init; } = TimeSpan.FromMinutes(1);

    /// <summary>How long to run more examples after one failed, to find other bugs.</summary>
    internal TimeSpan OtherBugsTimeLimit { get; init; } = TimeSpan.FromSeconds(5);

    /// <summary>How long to look for other values that fail.</summary>
    internal TimeSpan ExplainTimeLimit { get; init; } = TimeSpan.FromSeconds(2);

    /// <summary>How long to run more examples when a label seems too rare, unless the first ones took longer.</summary>
    internal TimeSpan LabelTimeLimit { get; init; } = TimeSpan.FromSeconds(10);

    /// <summary>
    /// How long to repeat a test that measures how the time grows and draws no values. Each repeat takes seconds and is a full search of
    /// its own.
    /// </summary>
    internal TimeSpan MeasuringTimeLimit { get; init; } = TimeSpan.FromSeconds(30);

    /// <summary>How long an example may take that was running when an earlier test process ended.</summary>
    internal TimeSpan HangTimeLimit { get; init; } = TimeSpan.FromSeconds(30);

    /// <summary>
    /// How much longer than <see cref="Deadline"/> to wait at least for an example, before it counts as one that never ends. A busy
    /// machine can hold up any thread for seconds.
    /// </summary>
    internal TimeSpan LeastExtraTime { get; init; } = TimeSpan.FromSeconds(5);

    /// <summary>
    /// The same as <see cref="LeastExtraTime"/> for the first example of a test, for which .NET also has to load and compile the code.
    /// </summary>
    internal TimeSpan LeastExtraTimeForFirst { get; init; } = TimeSpan.FromSeconds(30);

    /// <summary>
    /// How long to wait for an example that missed <paramref name="deadline"/>, on top of it. If it still runs then, it is one that never
    /// ends.
    /// </summary>
    /// <param name="deadline">The deadline of the example.</param>
    /// <param name="isFirst">Whether it is the first example of the test.</param>
    /// <param name="timeLeft">
    /// What is left of <see cref="TimeLimit"/>, if there is one. It can shorten the longer wait for the first example, but not to less than
    /// the others get.
    /// </param>
    internal TimeSpan ExtraTimeFor(TimeSpan deadline, bool isFirst, TimeSpan? timeLeft)
    {
        var least = isFirst ? LeastExtraTimeForFirst : LeastExtraTime;
        if (timeLeft - deadline is { } untilLimit && untilLimit < least)
        {
            least = untilLimit > LeastExtraTime ? untilLimit : LeastExtraTime;
        }

        return deadline > least ? deadline : least;
    }

    /// <summary>Where the examples are that ran when a test process ended.</summary>
    internal UnfinishedExamples Unfinished { get; init; } = UnfinishedExamples.Shared;

    /// <summary>The test method or state machine type, which leads to the code under test.</summary>
    internal MemberInfo? Test { get; init; }

    /// <summary>Another method that leads to code under test, when two implementations are compared.</summary>
    internal MemberInfo? OtherTest { get; init; }

    /// <summary>Gets the first example that fails, before shrinking, and then each smaller one, with what it threw.</summary>
    internal Action<IReadOnlyList<IRNode>, Exception>? OnCounterexample { get; init; }

    /// <summary>Set by test framework adapters to populate the <c>test.name</c> tag on trace spans.</summary>
    internal string? TestName { get; init; }

    /// <summary>Set by test framework adapters to populate the <c>test.class.name</c> tag on trace spans.</summary>
    internal string? TestClassName { get; init; }

    /// <summary>The constants to try, or <see langword="null"/> when they are turned off or the test isn't known.</summary>
    internal CodeConstants? FindConstants()
    {
        return !UseCodeConstants || Test is null ? null
            : OtherTest is null ? CodeConstants.For(Test)
            : CodeConstants.Combine(CodeConstants.For(Test), CodeConstants.For(OtherTest));
    }
}