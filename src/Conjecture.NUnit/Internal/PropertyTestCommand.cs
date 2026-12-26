// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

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

internal sealed class PropertyTestCommand(TestCommand innerCommand, SettingsOverrides overrides)
    : DelegatingTestCommand(innerCommand)
{

    [RequiresDynamicCode("Property test execution uses MakeGenericMethod for typed strategy dispatch.")]
    [RequiresUnreferencedCode("Property test execution accesses parameter type metadata that may be trimmed.")]
    public override TestResult Execute(TestExecutionContext context)
    {
        var methodInfo = context.CurrentTest.Method!.MethodInfo;
        var testInstance = context.TestObject;
        var methodParams = methodInfo.GetParameters();

        var sampleAttrs = methodInfo
            .GetCustomAttributes(typeof(SampleAttribute), inherit: false)
            .Cast<SampleAttribute>()
            .ToArray();

        foreach (var sa in sampleAttrs)
        {
            TestCaseHelper.ValidateSampleArgs(sa, methodParams);
        }

        var logger = TestOutputLogger.FromWriteLine(msg => TestContext.Out.WriteLine(msg));
        var settings = SettingsResolver.Resolve(methodInfo, overrides, logger);

        var dbPath = Path.Combine(settings.DatabasePath, "conjecture.db");
        var testIdHash = TestCaseHelper.ComputeTestId(methodInfo);
        var isAsync = TestCaseHelper.IsAsyncReturnType(methodInfo.ReturnType);

        try
        {
            var explicitCount = 0;
            Exception? explicitFailure = null;

            foreach (var sa in sampleAttrs)
            {
                try
                {
                    RunTask(RunExample(methodInfo, testInstance, sa.Arguments!));
                    explicitCount++;
                }
                catch (Exception ex) when (ex is not TestStoppedException)
                {
                    explicitFailure = new Exception(
                        TestCaseHelper.BuildSampleFailureMessage(sa, methodParams, ex),
                        ex);
                    break;
                }
            }

            if (explicitFailure is not null)
            {
                context.CurrentResult.SetResult(ResultState.Failure, explicitFailure.Message);
                return context.CurrentResult;
            }

            using ExampleDatabase db = new(dbPath, settings.Logger);
            var runTask = TestRunner.RunAsync(settings, async data =>
            {
                var args = SharedParameterStrategyResolver.Resolve(methodParams, data);
                await RunExample(methodInfo, testInstance, args);
            }, db, testIdHash);

            // NUnit constraint: DelegatingTestCommand.Execute() has no async override.
            // TODO: revisit when NUnit provides an async test command API.
            // GetAwaiter().GetResult() is unavoidable here; safe on NUnit's thread-pool threads.
            var result = runTask.GetAwaiter().GetResult();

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
                            isAsync,
                            reproParams,
                            result.Seed,
                            result.ExampleCount,
                            result.ShrinkCount,
                            Conjecture.Internal.TestFramework.NUnit,
                            DateTimeOffset.UtcNow,
                            TestCaseHelper.ReturnsBool(methodInfo.ReturnType));
                        ReproFileBuilder.WriteToFile(reproContext, settings.ReproductionPath);
                    }
                    catch (Exception)
                    {
                        // Repro export must not propagate.
                    }
                }

                context.CurrentResult.SetResult(
                    ResultState.Failure,
                    TestCaseHelper.BuildFailureMessage(result, methodParams));
            }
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
    /// Runs one example. <c>Assert.Pass</c> ends the example, <c>Assume.That</c> and <c>Assert.Inconclusive</c> reject it like
    /// <see cref="Property.Assume"/>, and <c>Assert.Ignore</c> ends the whole test.
    /// </summary>
    [RequiresUnreferencedCode("Awaits ValueTask<T> results via reflection; not trim-safe.")]
    private static async Task RunExample(MethodInfo method, object? instance, object[] args)
    {
        // NUnit adds up the failed assertions of a test. Keep those of other examples out of this one's message.
        var testOutput = TestExecutionContext.CurrentContext.CurrentResult.OutWriter;
        using TestExecutionContext.IsolatedContext isolated = new();
        var exampleResult = TestExecutionContext.CurrentContext.CurrentResult;
        try
        {
            await TestCaseHelper.InvokeAsync(method, instance, args);
        }
        catch (SuccessException)
        {
        }
        catch (InconclusiveException ex)
        {
            throw new UnsatisfiedAssumptionException(ex.Message);
        }
        catch (IgnoreException ex)
        {
            throw new TestStoppedException(ex);
        }
        finally
        {
            testOutput.Write(exampleResult.Output);
        }
    }

    // NUnit constraint: Execute() is sync-only; no async alternative exists.
    private static void RunTask(Task task)
    {
        task.GetAwaiter().GetResult();
    }
}