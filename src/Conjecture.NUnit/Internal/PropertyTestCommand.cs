// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Reflection;

using Conjecture;
using Conjecture.Internal;

using NUnit.Framework;
using NUnit.Framework.Interfaces;
using NUnit.Framework.Internal;
using NUnit.Framework.Internal.Commands;

using ILogger = Microsoft.Extensions.Logging.ILogger;

namespace Conjecture.Internal;

internal sealed class PropertyTestCommand(TestCommand innerCommand, SettingsOverrides overrides, string sourceFile)
    : DelegatingTestCommand(innerCommand)
{
    private readonly bool isAsync = TestCaseHelper.IsAsyncReturnType(innerCommand.Test.Method!.ReturnType.Type);
    private bool usedFirstObject;
    private TestResult? setUpResult;
    private SetUpCost setUpCost = new();

    [RequiresDynamicCode("Property test execution uses MakeGenericMethod for typed strategy dispatch.")]
    [RequiresUnreferencedCode("Property test execution accesses parameter type metadata that may be trimmed.")]
    public override TestResult Execute(TestExecutionContext context)
    {
        var methodInfo = context.CurrentTest.Method!.MethodInfo;
        usedFirstObject = false;
        setUpResult = null;
        setUpCost = new();
        var methodParams = methodInfo.GetParameters();

        var logger = TestOutputLogger.FromWriteLine(msg => TestContext.Out.WriteLine(msg));
        var settings = SettingsResolver.Resolve(methodInfo, overrides, logger);

        var (exampleFolder, testId) = ExampleLocator.Locate(methodInfo, sourceFile, settings.ExamplesPath);

        try
        {
            var explicitCount = 0;
            Exception? explicitFailure = null;

            foreach (var arguments in AttributeValue.GetExamples(methodInfo))
            {
                try
                {
                    using var scope = CurrentExample.StartExplicit();
                    RunTask(RunExample(context, () => arguments));
                    explicitCount++;
                }
                catch (Exception ex) when (ex is not TestStoppedException)
                {
                    explicitFailure = new Exception(
                        TestCaseHelper.BuildExampleFailureMessage(arguments, methodParams, ex),
                        ex);
                    break;
                }
            }

            if (explicitFailure is not null)
            {
                context.CurrentResult.SetResult(ResultState.Failure, explicitFailure.Message);
                return context.CurrentResult;
            }

            ExampleDatabase db = new(exampleFolder, settings.Logger);
            var runTask = TestRunner.RunAsync(settings, async data =>
            {
                await RunExample(context, () => SharedParameterStrategyResolver.Resolve(methodParams, data));
            }, db, testId, (nodes, seed) => TestCaseHelper.DescribeExample(nodes, seed, methodParams));

            // NUnit constraint: DelegatingTestCommand.Execute() has no async override.
            // TODO: revisit when NUnit provides an async test command API.
            // GetAwaiter().GetResult() is unavoidable here; safe on NUnit's thread-pool threads.
            var result = runTask.GetAwaiter().GetResult();

            setUpCost.Report(settings.Logger, "[OneTimeSetUp]");

            if (explicitCount > 0)
            {
                result = TestRunResult.WithExtraExamples(result, explicitCount);
            }

            if (result.Passed)
            {
                context.CurrentResult.SetResult(ResultState.Success);
            }
            else
            {
                ReproFileBuilder.Export(result, settings, context.TestObject?.GetType() ?? methodInfo.DeclaringType!, methodInfo, TestFramework.NUnit);
                context.CurrentResult.SetResult(
                    ResultState.Failure,
                    TestCaseHelper.BuildFailureMessage(result, methodParams));
            }
        }
        catch (TestStoppedException) when (setUpResult is not null)
        {
            context.CurrentResult.SetResult(setUpResult.ResultState, setUpResult.Message, setUpResult.StackTrace);
        }
        catch (TestStoppedException stopped)
        {
            context.CurrentResult.RecordException(stopped.InnerException!);
        }
        catch (Exception ex)
        {
            context.CurrentResult.RecordException(ex);
        }

        return context.CurrentResult;
    }

    /// <summary>
    /// Generates the arguments of one example and runs it with the setup and the cleanup. The arguments can have assertions too, such
    /// as the invariant of a state machine. <c>Assert.Pass</c> ends the example, <c>Assume.That</c> and <c>Assert.Inconclusive</c>
    /// reject it like <see cref="Property.Assume"/>, and <c>Assert.Ignore</c> ends the whole test. So does a setup that fails, because
    /// no example is to blame for that.
    /// </summary>
    private async Task RunExample(TestExecutionContext testContext, Func<object?[]> getArguments)
    {
        var started = Stopwatch.GetTimestamp();
        var testInstance = NextTestObject(testContext);
        var creationTime = Stopwatch.GetElapsedTime(started);

        // NUnit adds up the failed assertions of a test. Keep those of other examples out of this one's message.
        using TestExecutionContext.IsolatedContext isolated = new();
        var context = TestExecutionContext.CurrentContext;
        ExampleRun run = new(getArguments()) { CreationTime = creationTime };
        ExampleCommand.Current.Value = run;
        context.TestObject = testInstance;

        // NUnit's commands block, which would keep the deadline from stopping an async test.
        var result = isAsync ? await Task.Run(() => RunWithSetUp(context, run)) : RunWithSetUp(context, run);
        if (run.Failure is { } failure)
        {
            switch (failure.SourceException)
            {
                case InconclusiveException ex:
                    throw new UnsatisfiedAssumptionException(ex.Message);
                case IgnoreException ex:
                    throw new TestStoppedException(ex);
                default:
                    failure.Throw();
                    break;
            }
        }

        if (!run.Started)
        {
            setUpResult = result;
            throw new TestStoppedException(new InvalidOperationException(result.Message));
        }

        if (result.ResultState.Status == TestStatus.Failed)
        {
            throw new AssertionException(result.Message);
        }
    }

    private TestResult RunWithSetUp(TestExecutionContext context, ExampleRun run)
    {
        var started = Stopwatch.GetTimestamp();
        try
        {
            return innerCommand.Execute(context);
        }
        catch (Exception) when (run.Failure is not null)
        {
            // Without a setup or cleanup, nothing in NUnit catches what the test throws.
            return context.CurrentResult;
        }
        finally
        {
            setUpCost.Add(run.CreationTime + Stopwatch.GetElapsedTime(started) - run.TestTime);
        }
    }

    /// <summary>
    /// The test object for the next example. With <c>FixtureLifeCycle(LifeCycle.InstancePerTestCase)</c>, each example has its own, and
    /// NUnit already made the first one.
    /// </summary>
    private object? NextTestObject(TestExecutionContext context)
    {
        if (!usedFirstObject)
        {
            usedFirstObject = true;
            return context.TestObject;
        }

        for (var test = context.CurrentTest.Parent; test is not null; test = test.Parent)
        {
            if (test is TestFixture { TypeInfo: { IsStaticClass: false } type } fixture)
            {
                return ReferenceEquals(fixture.Fixture, context.TestObject) ? context.TestObject : type.Construct(fixture.Arguments);
            }
        }

        return context.TestObject;
    }

    // NUnit constraint: Execute() is sync-only; no async alternative exists.
    private static void RunTask(Task task)
    {
        task.GetAwaiter().GetResult();
    }
}