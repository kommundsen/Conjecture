// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
using System.Runtime.ExceptionServices;
using System.Text;

using Conjecture.Internal;

using Microsoft.Extensions.Logging;

namespace Conjecture;

/// <summary>Marks a method as a Conjecture property-based test (MSTest).</summary>
/// <inheritdoc/>
[AttributeUsage(AttributeTargets.Method, AllowMultiple = false)]
public sealed class PropertyTestAttribute(
    [CallerFilePath] string sourceFilePath = "",
    [CallerLineNumber] int sourceLineNumber = -1) : TestMethodAttribute(sourceFilePath, sourceLineNumber), IPropertyTest, IReproductionExport
{
    internal SettingsOverrides Overrides { get; } = new();

    /// <summary>Maximum number of examples to generate. Defaults to 100.</summary>
    public int MaxExamples
    {
        get => Overrides.MaxExamples ?? 100;
        set => Overrides.MaxExamples = value;
    }

    /// <summary>
    /// How long to run the test in seconds. The usual run is repeated with new seeds until the time is up or an example fails.
    /// 0, the default, means one run. The environment variable <c>CONJECTURE_DURATION_SECONDS</c> wins over this value.
    /// </summary>
    public int DurationSeconds
    {
        get => Overrides.DurationSeconds ?? 0;
        set => Overrides.DurationSeconds = value;
    }

    /// <summary>
    /// How long the whole test may take in seconds, together with shrinking. When the time is up, a test without a failure passes with the
    /// examples it has tested, at least one, and writes a warning. An example that already runs isn't stopped: set
    /// <see cref="DeadlineMilliseconds"/> for that. 0, the default, means no limit. The environment variable
    /// <c>CONJECTURE_DURATION_SECONDS</c> turns the limit off.
    /// </summary>
    public int TimeLimitSeconds
    {
        get => Overrides.TimeLimitSeconds ?? 0;
        set => Overrides.TimeLimitSeconds = value;
    }

    /// <summary>Fixed seed for deterministic runs. When not set, each run uses a random seed.</summary>
    public ulong Seed
    {
        get => Overrides.Seed ?? 0UL;
        set => Overrides.Seed = value;
    }

    /// <summary>Whether to use the example database. Defaults to <see langword="true"/>.</summary>
    public bool SaveExamples
    {
        get => Overrides.SaveExamples ?? true;
        set => Overrides.SaveExamples = value;
    }

    /// <summary>Deadline for each example in milliseconds. 0 means no deadline.</summary>
    public int DeadlineMilliseconds
    {
        get => Overrides.DeadlineMilliseconds ?? 0;
        set => Overrides.DeadlineMilliseconds = value;
    }

    /// <summary>
    /// How much memory an example may allocate in megabytes. Memory that is freed again counts too, and memory outside of .NET doesn't.
    /// 0, the default, means no limit.
    /// </summary>
    public int MemoryLimitMegabytes
    {
        get => Overrides.MemoryLimitMegabytes ?? 0;
        set => Overrides.MemoryLimitMegabytes = value;
    }

    /// <summary>Whether to run a targeting phase after generation. Defaults to <see langword="true"/>.</summary>
    public bool UseTargeting
    {
        get => Overrides.UseTargeting ?? true;
        set => Overrides.UseTargeting = value;
    }

    /// <summary>Fraction of MaxExamples budget allocated to the targeting phase. Defaults to 0.5.</summary>
    public double TargetingProportion
    {
        get => Overrides.TargetingProportion ?? 0.5;
        set => Overrides.TargetingProportion = value;
    }

    /// <summary>Whether to say in the failure message which other values fail. Runs a failing test up to a few hundred more times, for at most 2 seconds. Defaults to <see langword="true"/>.</summary>
    public bool ExplainFailures
    {
        get => Overrides.ExplainFailures ?? true;
        set => Overrides.ExplainFailures = value;
    }

    /// <summary>Whether to look for other bugs after the first failing example, and report up to 5 different failures. A failing test then runs its other examples too, for at most 5 seconds. Defaults to <see langword="true"/>.</summary>
    public bool ReportMultipleBugs
    {
        get => Overrides.ReportMultipleBugs ?? true;
        set => Overrides.ReportMultipleBugs = value;
    }

    /// <summary>Whether to try the constants in the code that a test calls, such as 4096 for <c>if (size == 4096)</c>. Defaults to <see langword="true"/>.</summary>
    public bool UseCodeConstants
    {
        get => Overrides.UseCodeConstants ?? true;
        set => Overrides.UseCodeConstants = value;
    }

    /// <summary>Whether to export a reproduction file on test failure. Defaults to <see langword="false"/>.</summary>
    public bool ExportReproduction
    {
        get => Overrides.ExportReproduction ?? false;
        set => Overrides.ExportReproduction = value;
    }

    /// <summary>
    /// Folder for exported reproduction files. A relative path starts at the project folder of the tests. The project also compiles the files,
    /// unless a folder in the path starts with a dot. Defaults to <c>.conjecture/repros/</c>.
    /// </summary>
    public string ReproductionPath
    {
        get => Overrides.ReproductionPath ?? ".conjecture/repros/";
        set => Overrides.ReproductionPath = value;
    }

    /// <inheritdoc/>
    [RequiresDynamicCode("Property test execution uses MakeGenericMethod for typed strategy dispatch.")]
    [RequiresUnreferencedCode("Property test execution accesses parameter type metadata that may be trimmed.")]
    public override async Task<TestResult[]> ExecuteAsync(ITestMethod testMethod)
    {
        // MSTest only captures the console while it calls the test method itself.
        StringBuilder log = new();
        var started = Stopwatch.GetTimestamp();
        TestResult[] results;
        try
        {
            results = await RunExamples(testMethod, TestOutputLogger.FromWriteLine(line => log.AppendLine(line)));
        }
        catch (Exception ex)
        {
            // MSTest would call it a bug in this attribute, and leave out the log.
            results = [new TestResult { Outcome = UnitTestOutcome.Failed, TestFailureException = ex }];
        }

        results[0].LogOutput += log.ToString();
        results[0].Duration = Stopwatch.GetElapsedTime(started);
        return results;
    }

    [RequiresDynamicCode("Property test execution uses MakeGenericMethod for typed strategy dispatch.")]
    [RequiresUnreferencedCode("Property test execution accesses parameter type metadata that may be trimmed.")]
    private async Task<TestResult[]> RunExamples(ITestMethod testMethod, ILogger logger)
    {
        var methodInfo = testMethod.MethodInfo;
        var methodParams = testMethod.ParameterTypes;

        var examples = AttributeValue.GetExamples(methodInfo);

        var settings = SettingsResolver.Resolve(methodInfo, Overrides, logger);

        var (exampleFolder, testId) = ExampleLocator.Locate(methodInfo, DeclaringFilePath, settings.ExamplesPath);

        var explicitCount = 0;
        Exception? explicitFailure = null;

        foreach (var arguments in examples)
        {
            TestResult invResult;
            using (CurrentExample.StartExplicit())
            {
                invResult = await testMethod.InvokeAsync(arguments!);
            }

            if (invResult.Outcome != UnitTestOutcome.Passed)
            {
                if (invResult.Outcome == UnitTestOutcome.Inconclusive)
                {
                    return [invResult];
                }

                var failure = Unwrap(invResult.TestFailureException) ?? new Exception($"The example failed with outcome: {invResult.Outcome}");
                explicitFailure = new AssertFailedException(TestCaseHelper.BuildExampleFailureMessage(arguments, methodParams, failure), failure);
                break;
            }

            explicitCount++;
        }

        if (explicitFailure is not null)
        {
            return [new TestResult { Outcome = UnitTestOutcome.Failed, TestFailureException = explicitFailure }];
        }

        ExampleDatabase db = new(exampleFolder, settings.Logger);
        TestRunResult result;
        TestResult? inconclusive = null;
        try
        {
            result = await TestRunner.RunAsync(settings, async data =>
            {
                var args = SharedParameterStrategyResolver.Resolve(methodParams, data);
                var invResult = await testMethod.InvokeAsync(args);
                if (invResult.Outcome == UnitTestOutcome.Passed)
                {
                    return;
                }

                var ex = Unwrap(invResult.TestFailureException) ?? new Exception("Property test invocation failed");
                if (invResult.Outcome == UnitTestOutcome.Inconclusive)
                {
                    inconclusive = invResult;
                    throw new TestStoppedException(ex);
                }

                ExceptionDispatchInfo.Capture(ex).Throw();
            }, db, testId, (nodes, seed) => TestCaseHelper.DescribeExample(nodes, seed, methodParams));
        }
        catch (TestStoppedException)
        {
            return [inconclusive!];
        }

        if (explicitCount > 0)
        {
            result = TestRunResult.WithExtraExamples(result, explicitCount);
        }

        if (result.Passed)
        {
            return [new TestResult { Outcome = UnitTestOutcome.Passed }];
        }

        ReproFileBuilder.Export(result, settings, methodInfo.DeclaringType!, methodInfo, TestFramework.MSTest);
        return
        [
            new TestResult
            {
                Outcome = UnitTestOutcome.Failed,
                TestFailureException = new AssertFailedException(
                    TestCaseHelper.BuildFailureMessage(result, methodParams), result.Failure!),
            }
        ];
    }

    /// <summary>MSTest hands over its own exception with the one that the test threw inside.</summary>
    private static Exception? Unwrap(Exception? failure)
    {
        return failure is { InnerException: { } thrown } && failure.GetType().Assembly.GetName().Name!.StartsWith("MSTest", StringComparison.Ordinal)
            ? thrown
            : failure;
    }
}