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
public sealed partial class PropertyTestAttribute(
    [CallerFilePath] string sourceFilePath = "",
    [CallerLineNumber] int sourceLineNumber = -1) : TestMethodAttribute(sourceFilePath, sourceLineNumber), IPropertyTest, IReproductionExport
{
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