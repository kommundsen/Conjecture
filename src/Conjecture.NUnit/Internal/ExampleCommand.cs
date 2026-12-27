// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.ExceptionServices;

using NUnit.Framework;
using NUnit.Framework.Interfaces;
using NUnit.Framework.Internal;
using NUnit.Framework.Internal.Commands;

namespace Conjecture.Internal;

/// <summary>Calls the test method for one example. NUnit runs the setup and the cleanup around it.</summary>
internal sealed class ExampleCommand(TestCommand innerCommand) : DelegatingTestCommand(innerCommand)
{
    /// <summary>The example to run. An example that took too long can still run while the next one starts, so each has its own.</summary>
    internal static AsyncLocal<ExampleRun?> Current { get; } = new();

    [UnconditionalSuppressMessage("Trimming", "IL2026", Justification = "PropertyTestCommand.Execute, the only caller, says that it is not trim-safe.")]
    public override TestResult Execute(TestExecutionContext context)
    {
        var run = Current.Value!;
        run.Started = true;
        var started = Stopwatch.GetTimestamp();
        try
        {
            TestCaseHelper.InvokeAsync(context.CurrentTest.Method!.MethodInfo, context.TestObject, run.Arguments).GetAwaiter().GetResult();
        }
        catch (SuccessException)
        {
        }
        catch (Exception ex)
        {
            // NUnit only keeps the message of an exception.
            run.Failure = ExceptionDispatchInfo.Capture(ex);
            throw;
        }
        finally
        {
            run.TestTime = Stopwatch.GetElapsedTime(started);
        }

        context.CurrentResult.SetResult(ResultState.Success);
        return context.CurrentResult;
    }
}
