// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.ExceptionServices;
using System.Text;

using Conjecture;
using Conjecture.Internal;

using Microsoft.Extensions.Logging;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Conjecture;

/// <summary>Marks a method as a Conjecture property-based test (MSTest).</summary>
/// <inheritdoc/>
[AttributeUsage(AttributeTargets.Method, AllowMultiple = false)]
public sealed class PropertyTestAttribute(
    [CallerFilePath] string sourceFile = "",
    [CallerLineNumber] int sourceLine = -1) : TestMethodAttribute(sourceFile, sourceLine), IPropertyTest, IReproductionExport
{
    internal SettingsOverrides Overrides { get; } = new();

    /// <summary>Maximum number of examples to generate. Defaults to 100.</summary>
    public int MaxExamples
    {
        get => Overrides.MaxExamples ?? 100;
        set => Overrides.MaxExamples = value;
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

    /// <summary>Output path for exported reproduction files. Defaults to <c>.conjecture/repros/</c>.</summary>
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
        return results;
    }

    [RequiresDynamicCode("Property test execution uses MakeGenericMethod for typed strategy dispatch.")]
    [RequiresUnreferencedCode("Property test execution accesses parameter type metadata that may be trimmed.")]
    private async Task<TestResult[]> RunExamples(ITestMethod testMethod, ILogger logger)
    {
        var methodInfo = testMethod.MethodInfo;
        var methodParams = testMethod.ParameterTypes;

        var sampleAttrs = methodInfo
            .GetCustomAttributes(typeof(SampleAttribute), inherit: false)
            .Cast<SampleAttribute>()
            .ToArray();

        foreach (var sa in sampleAttrs)
        {
            TestCaseHelper.ValidateSampleArgs(sa, methodParams);
        }

        var settings = SettingsResolver.Resolve(methodInfo, Overrides, logger);

        var (exampleFolder, testId) = ExampleLocator.Locate(methodInfo, DeclaringFilePath, settings.ExamplesPath);

        var explicitCount = 0;
        Exception? explicitFailure = null;

        foreach (var sa in sampleAttrs)
        {
            var sampleArgs = Array.ConvertAll(sa.Arguments, a => a!);
            var invResult = await testMethod.InvokeAsync(sampleArgs);
            if (invResult.Outcome != UnitTestOutcome.Passed)
            {
                if (invResult.Outcome == UnitTestOutcome.Inconclusive)
                {
                    return [invResult];
                }

                var failure = Unwrap(invResult.TestFailureException) ?? new Exception($"Sample failed with outcome: {invResult.Outcome}");
                explicitFailure = new AssertFailedException(TestCaseHelper.BuildSampleFailureMessage(sa, methodParams, failure), failure);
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
            }, db, testId);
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

        if (settings.ExportReproduction && result.Counterexample is not null)
        {
            try
            {
                var replay = ConjectureData.ForRecord(result.Counterexample);
                var values = SharedParameterStrategyResolver.Resolve(methodParams, replay);
                IEnumerable<(string Name, object? Value, Type Type)> reproParams = methodParams.Zip(values,
                    static (p, v) => (p.Name!, (object?)v, p.ParameterType));
                ReproContext reproContext = new(
                    methodInfo.DeclaringType?.Name ?? "UnknownClass",
                    methodInfo.Name,
                    TestCaseHelper.IsAsyncReturnType(methodInfo.ReturnType),
                    reproParams,
                    result.Seed,
                    result.ExampleCount,
                    result.ShrinkCount,
                    Conjecture.Internal.TestFramework.MSTest,
                    DateTimeOffset.UtcNow);
                ReproFileBuilder.WriteToFile(reproContext, settings.ReproductionPath);
            }
            catch (Exception)
            {
                // Repro export must not propagate.
            }
        }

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