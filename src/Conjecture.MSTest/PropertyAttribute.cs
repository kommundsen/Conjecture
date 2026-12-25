// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.ExceptionServices;

using Conjecture.Core;
using Conjecture.Core.Internal;

using Microsoft.Extensions.Logging;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Conjecture.MSTest;

/// <summary>Marks a method as a Conjecture property-based test (MSTest).</summary>
/// <inheritdoc/>
[AttributeUsage(AttributeTargets.Method, AllowMultiple = false)]
public sealed class PropertyAttribute(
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
    public bool Database
    {
        get => Overrides.Database ?? true;
        set => Overrides.Database = value;
    }

    /// <summary>Maximum number of times a strategy may reject a value. Defaults to 5.</summary>
    public int MaxStrategyRejections
    {
        get => Overrides.MaxStrategyRejections ?? 5;
        set => Overrides.MaxStrategyRejections = value;
    }

    /// <summary>Deadline for each test run in milliseconds. 0 means no deadline.</summary>
    public int DeadlineMs
    {
        get => Overrides.DeadlineMs ?? 0;
        set => Overrides.DeadlineMs = value;
    }

    /// <summary>Whether to run a targeting phase after generation. Defaults to <see langword="true"/>.</summary>
    public bool Targeting
    {
        get => Overrides.Targeting ?? true;
        set => Overrides.Targeting = value;
    }

    /// <summary>Fraction of MaxExamples budget allocated to the targeting phase. Defaults to 0.5.</summary>
    public double TargetingProportion
    {
        get => Overrides.TargetingProportion ?? 0.5;
        set => Overrides.TargetingProportion = value;
    }

    /// <summary>Whether to export a reproduction file on test failure. Defaults to <see langword="false"/>.</summary>
    public bool ExportReproductionOnFailure
    {
        get => Overrides.ExportReproductionOnFailure ?? false;
        set => Overrides.ExportReproductionOnFailure = value;
    }

    /// <summary>Output path for exported reproduction files. Defaults to <c>.conjecture/repros/</c>.</summary>
    public string ReproductionOutputPath
    {
        get => Overrides.ReproductionOutputPath ?? ".conjecture/repros/";
        set => Overrides.ReproductionOutputPath = value;
    }

    /// <inheritdoc/>
    [RequiresDynamicCode("Property test execution uses MakeGenericMethod for typed strategy dispatch.")]
    [RequiresUnreferencedCode("Property test execution accesses parameter type metadata that may be trimmed.")]
    public override async Task<TestResult[]> ExecuteAsync(ITestMethod testMethod)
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

        var logger = TestOutputLogger.FromWriteLine(Console.WriteLine);
        var settings = SettingsResolver.Resolve(methodInfo, Overrides, logger);

        var dbPath = Path.Combine(settings.DatabasePath, "conjecture.db");
        var testIdHash = TestCaseHelper.ComputeTestId(methodInfo);

        var explicitCount = 0;
        Exception? explicitFailure = null;

        foreach (var sa in sampleAttrs)
        {
            var sampleArgs = Array.ConvertAll(sa.Arguments, a => a!);
            var invResult = await testMethod.InvokeAsync(sampleArgs);
            if (invResult.Outcome != UnitTestOutcome.Passed)
            {
                explicitFailure = invResult.TestFailureException
                    ?? new Exception(TestCaseHelper.BuildSampleFailureMessage(
                        sa, methodParams, new Exception($"Sample failed with outcome: {invResult.Outcome}")));
                break;
            }

            explicitCount++;
        }

        if (explicitFailure is not null)
        {
            return [new TestResult { Outcome = UnitTestOutcome.Failed, TestFailureException = explicitFailure }];
        }

        using ExampleDatabase db = new(dbPath, settings.Logger);
        var result = await TestRunner.RunAsync(settings, async data =>
        {
            var args = SharedParameterStrategyResolver.Resolve(methodParams, data);
            var invResult = await testMethod.InvokeAsync(args);
            if (invResult.Outcome != UnitTestOutcome.Passed)
            {
                var ex = invResult.TestFailureException ?? new Exception("Property test invocation failed");
                ExceptionDispatchInfo.Capture(ex).Throw();
            }
        }, db, testIdHash);

        if (explicitCount > 0)
        {
            result = TestRunResult.WithExtraExamples(result, explicitCount);
        }

        if (result.Passed)
        {
            return [new TestResult { Outcome = UnitTestOutcome.Passed }];
        }

        if (settings.ExportReproductionOnFailure && result.Counterexample is not null)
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
                    result.Seed!.Value,
                    result.ExampleCount,
                    result.ShrinkCount,
                    Conjecture.Core.Internal.TestFramework.MSTest,
                    DateTimeOffset.UtcNow);
                ReproFileBuilder.WriteToFile(reproContext, settings.ReproductionOutputPath);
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
                    TestCaseHelper.BuildFailureMessage(result, methodParams)),
            }
        ];
    }
}