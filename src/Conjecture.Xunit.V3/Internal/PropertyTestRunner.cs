// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using System.Runtime.ExceptionServices;

using Conjecture;
using Conjecture.Internal;

using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

using Xunit.Sdk;
using Xunit.v3;

namespace Conjecture.Internal;

/// <summary>
/// Runs a property like xUnit runs a fact, with the same setup, cleanup and skipping. All examples run where the
/// method of a fact is called once, so they share one instance of the test class.
/// </summary>
internal sealed class PropertyTestRunner : XunitTestRunnerBase<XunitTestRunnerContext, IXunitTest>
{
    internal static PropertyTestRunner Instance { get; } = new();

    internal async ValueTask<RunSummary> Run(
        IXunitTest test,
        IMessageBus messageBus,
        object?[] constructorArguments,
        ExplicitOption explicitOption,
        ExceptionAggregator aggregator,
        CancellationTokenSource cancellationTokenSource,
        ParallelMode parallelMode,
        ExecutionScheduler scheduler,
        IReadOnlyCollection<IBeforeAfterTestAttribute> beforeAfterAttributes,
        FixtureMappingManager fixtureMappings)
    {
        await using XunitTestRunnerContext context = new(
            test, explicitOption, messageBus, aggregator, cancellationTokenSource, parallelMode, scheduler,
            beforeAfterAttributes, constructorArguments, fixtureMappings);
        await context.InitializeAsync();
        return await Run(context);
    }

    [UnconditionalSuppressMessage("Trimming", "IL2026", Justification = "PropertyTestCase.Run, the only caller, says that it is not trim-safe.")]
    [UnconditionalSuppressMessage("AOT", "IL3050", Justification = "PropertyTestCase.Run, the only caller, says that it is not AOT-safe.")]
    protected override ValueTask<TimeSpan> InvokeTest(XunitTestRunnerContext ctxt, object? testClassInstance)
    {
        return ExecutionTimer.MeasureAsync(() => ctxt.Aggregator.RunAsync(async () =>
        {
            try
            {
                await RunExamples(ctxt, testClassInstance);
            }
            catch (TestStoppedException stopped)
            {
                ExceptionDispatchInfo.Capture(stopped.InnerException!).Throw();
            }
        }));
    }

    [RequiresDynamicCode("Property test execution uses MakeGenericMethod for typed strategy dispatch.")]
    [RequiresUnreferencedCode("Property test execution accesses parameter type metadata that may be trimmed.")]
    private static async ValueTask RunExamples(XunitTestRunnerContext context, object? instance)
    {
        var methodInfo = context.Test.TestMethod.Method;
        var logsToOutput = context.ConstructorArguments.Length > 0 && Xunit.TestContext.Current.TestOutputHelper is not null;
        var logger = logsToOutput
            ? TestOutputLogger.FromWriteLine(Xunit.TestContext.Current.TestOutputHelper!.WriteLine)
            : NullLogger.Instance;

        var attribute = methodInfo.GetCustomAttribute<PropertyTestAttribute>()!;
        var settings = SettingsResolver.Resolve(methodInfo, attribute.Overrides, logger);

        var dbPath = Path.Combine(settings.DatabasePath, "conjecture.db");
        var testIdHash = TestCaseHelper.ComputeTestId(methodInfo);

        var methodParams = methodInfo.GetParameters();

        var sampleAttrs = methodInfo
            .GetCustomAttributes(typeof(SampleAttribute), inherit: false)
            .Cast<SampleAttribute>()
            .ToArray();

        foreach (var sa in sampleAttrs)
        {
            TestCaseHelper.ValidateSampleArgs(sa, methodParams);
        }

        var explicitCount = 0;

        foreach (var sa in sampleAttrs)
        {
            try
            {
                await TestCaseHelper.InvokeAsync(methodInfo, instance, sa.Arguments!);
                explicitCount++;
            }
            catch (Exception ex) when (context.GetSkipReason(ex) is null)
            {
                throw new Exception(TestCaseHelper.BuildSampleFailureMessage(sa, methodParams, ex), ex);
            }
        }

        using ExampleDatabase db = new(dbPath, settings.Logger);
        var result = await TestRunner.RunAsync(settings, async data =>
        {
            var args = SharedParameterStrategyResolver.Resolve(methodParams, data);
            try
            {
                await TestCaseHelper.InvokeAsync(methodInfo, instance, args);
            }
            catch (Exception ex) when (context.GetSkipReason(ex) is not null)
            {
                throw new TestStoppedException(ex);
            }
        }, db, testIdHash);

        if (explicitCount > 0)
        {
            result = TestRunResult.WithExtraExamples(result, explicitCount);
        }

        if (!result.Passed)
        {
            if (settings.ExportReproduction && result.Counterexample is not null)
            {
                try
                {
                    var replay = ConjectureData.ForRecord(result.Counterexample);
                    var values = SharedParameterStrategyResolver.Resolve(methodParams, replay);
                    IEnumerable<(string Name, object? Value, Type Type)> reproParams = methodParams.Zip(values,
                        static (p, v) => (p.Name!, (object?)v, p.ParameterType));
                    ReproContext reproContext = new(
                        context.Test.TestMethod.TestClass.Class.Name,
                        methodInfo.Name,
                        TestCaseHelper.IsAsyncReturnType(methodInfo.ReturnType),
                        reproParams,
                        result.Seed,
                        result.ExampleCount,
                        result.ShrinkCount,
                        Conjecture.Internal.TestFramework.Xunit,
                        DateTimeOffset.UtcNow,
                        TestCaseHelper.ReturnsBool(methodInfo.ReturnType));
                    ReproFileBuilder.WriteToFile(reproContext, settings.ReproductionPath);
                }
                catch (Exception ex)
                {
                    settings.Logger.LogError(ex, "Failed to write repro file");
                }
            }

            // xUnit shows the stack trace of the inner exception.
            throw new Exception(TestCaseHelper.BuildFailureMessage(result, methodParams, withStackTrace: false), result.Failure);
        }
    }
}