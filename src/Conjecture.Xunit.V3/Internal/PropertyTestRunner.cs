// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using System.Runtime.ExceptionServices;

using Conjecture;
using Conjecture.Internal;

using Microsoft.Extensions.Logging;

using Xunit.Sdk;
using Xunit.v3;

namespace Conjecture.Internal;

/// <summary>
/// Runs each example of a property like xUnit runs a fact: with its own instance of the test class, setup and cleanup.
/// </summary>
internal sealed class PropertyTestRunner(IReadOnlyCollection<IBeforeAfterTestAttribute> beforeAfterAttributes) : XunitTestRunnerBase<XunitTestRunnerContext, IXunitTest>
{
    private readonly SetUpCost setUpCost = new();

    internal async ValueTask<RunSummary> Run(
        IXunitTest test,
        IMessageBus messageBus,
        object?[] constructorArguments,
        ExplicitOption explicitOption,
        ExceptionAggregator aggregator,
        CancellationTokenSource cancellationTokenSource,
        ParallelMode parallelMode,
        ExecutionScheduler scheduler,
        FixtureMappingManager fixtureMappings)
    {
        await using XunitTestRunnerContext context = new(
            test, explicitOption, messageBus, aggregator, cancellationTokenSource, parallelMode, scheduler,
            beforeAfterTestAttributes: [], constructorArguments, fixtureMappings);
        await context.InitializeAsync();
        return await Run(context);
    }

    /// <summary>Makes no instance, because each example gets its own.</summary>
    protected override ValueTask<(object? Instance, SynchronizationContext? SyncContext, ExecutionContext? ExecutionContext)> CreateTestClassInstance(
        XunitTestRunnerContext ctxt)
    {
        return new((null, SynchronizationContext.Current, ExecutionContext.Capture()));
    }

    [UnconditionalSuppressMessage("Trimming", "IL2026", Justification = "PropertyTestCase.Run, the only caller, says that it is not trim-safe.")]
    [UnconditionalSuppressMessage("AOT", "IL3050", Justification = "PropertyTestCase.Run, the only caller, says that it is not AOT-safe.")]
    protected override ValueTask<TimeSpan> InvokeTest(XunitTestRunnerContext ctxt, object? testClassInstance)
    {
        return ExecutionTimer.MeasureAsync(() => ctxt.Aggregator.RunAsync(async () =>
        {
            try
            {
                await RunExamples(ctxt);
            }
            catch (TestStoppedException stopped)
            {
                ExceptionDispatchInfo.Capture(stopped.InnerException!).Throw();
            }
        }));
    }

    [RequiresDynamicCode("Property test execution uses MakeGenericMethod for typed strategy dispatch.")]
    [RequiresUnreferencedCode("Property test execution accesses parameter type metadata that may be trimmed.")]
    private async ValueTask RunExamples(XunitTestRunnerContext context)
    {
        var methodInfo = context.Test.TestMethod.Method;
        var logger = TestOutputLogger.FromWriteLine(Xunit.TestContext.Current.TestOutputHelper is { } output ? output.WriteLine : null);

        var attribute = methodInfo.GetCustomAttribute<PropertyTestAttribute>()!;
        var settings = SettingsResolver.Resolve(methodInfo, attribute.Overrides, logger);

        var (exampleFolder, testId) = ExampleLocator.Locate(methodInfo, attribute.SourceFilePath, settings.ExamplesPath);

        var methodParams = methodInfo.GetParameters();

        var explicitCount = 0;

        foreach (var arguments in AttributeValue.GetExamples(methodInfo))
        {
            try
            {
                using var scope = CurrentExample.StartExplicit();
                await RunExample(context, arguments);
                explicitCount++;
            }
            catch (Exception ex) when (ex is not TestStoppedException && context.GetSkipReason(ex) is null)
            {
                throw PropertyFailedException.InPlaceOf(ex, TestCaseHelper.BuildExampleFailureMessage(arguments, methodParams, ex));
            }
        }

        ExampleDatabase db = new(exampleFolder, settings.Logger);
        var result = await TestRunner.RunAsync(settings, async data =>
        {
            var args = SharedParameterStrategyResolver.Resolve(methodParams, data);
            try
            {
                await RunExample(context, args);
            }
            catch (Exception ex) when (context.GetSkipReason(ex) is not null)
            {
                throw new TestStoppedException(ex);
            }
        }, db, testId, (nodes, seed) => TestCaseHelper.DescribeExample(nodes, seed, methodParams));

        setUpCost.Report(settings.Logger, "a class fixture (IClassFixture<T>)");

        if (explicitCount > 0)
        {
            result = TestRunResult.WithExtraExamples(result, explicitCount);
        }

        if (!result.Passed)
        {
            ReproFileBuilder.Export(result, settings, context.Test.TestMethod.TestClass.Class, methodInfo, TestFramework.Xunit);

            throw PropertyFailedException.InPlaceOf(result.Failure!, TestCaseHelper.BuildFailureMessage(result, methodParams, withStackTrace: false));
        }
    }

    /// <summary>Runs one example with a new instance of the test class. If its setup fails, no example is to blame, and the test ends.</summary>
    [RequiresUnreferencedCode("Awaits ValueTask<T> results via reflection; not trim-safe.")]
    private async Task RunExample(XunitTestRunnerContext context, object?[] arguments)
    {
        var started = Stopwatch.GetTimestamp();
        object? instance = null;
        var synchronization = SynchronizationContext.Current;
        var execution = ExecutionContext.Capture();
        if (IsTestClassCreatable(context))
        {
            try
            {
                (instance, synchronization, execution) = await base.CreateTestClassInstance(context);
            }
            catch (Exception ex)
            {
                throw new TestStoppedException(ex);
            }
        }

        // The test sees the AsyncLocal values that the constructor set, like in a fact.
        Task? example = null;
        ExecutionContext.Run(
            execution!,
            _ =>
            {
                SynchronizationContext.SetSynchronizationContext(synchronization);
                example = RunExample(context, instance, arguments, started);
            },
            null);
        await example!;
    }

    [RequiresUnreferencedCode("Awaits ValueTask<T> results via reflection; not trim-safe.")]
    private async Task RunExample(XunitTestRunnerContext context, object? instance, object?[] arguments, long started)
    {
        UpdateTestContext(instance);
        Exception? failure = null;
        Stack<IBeforeAfterTestAttribute> attributes = new();
        try
        {
            foreach (var attribute in beforeAfterAttributes)
            {
                attribute.Before(context.Method, context.Test);
                attributes.Push(attribute);
            }
        }
        catch (Exception ex)
        {
            failure = new TestStoppedException(ex);
        }

        var testTime = TimeSpan.Zero;
        if (failure is null)
        {
            var testStarted = Stopwatch.GetTimestamp();
            try
            {
                await TestCaseHelper.InvokeAsync(context.Method, instance, arguments);
            }
            catch (Exception ex)
            {
                failure = ex;
            }

            testTime = Stopwatch.GetElapsedTime(testStarted);
        }

        // The cleanup can ask whether the test failed.
        UpdateTestContext(instance, Xunit.TestResultState.FromException(0m, failure));
        while (attributes.TryPop(out var attribute))
        {
            try
            {
                attribute.After(context.Method, context.Test);
            }
            catch (Exception ex)
            {
                failure ??= ex;
            }
        }

        if (instance is not null)
        {
            try
            {
                await DisposeTestClassInstance(context, instance);
            }
            catch (Exception ex)
            {
                failure ??= ex;
            }
        }

        setUpCost.Add(Stopwatch.GetElapsedTime(started) - testTime);

        if (failure is not null)
        {
            ExceptionDispatchInfo.Capture(failure).Throw();
        }
    }
}
