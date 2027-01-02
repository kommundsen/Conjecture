// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.ExceptionServices;
using System.Text;

namespace Conjecture.Internal;

internal static class TestCaseHelper
{
    // The type and message of the exception are the same as in 1.0, so they can't tell it apart from one that the property threw.
    private static readonly ConditionalWeakTable<Exception, object?> ReturnedFalse = [];

    /// <param name="result">The failed run.</param>
    /// <param name="parameters">The parameters of the test.</param>
    /// <param name="withStackTrace">Whether to add the stack trace of the first failure. Those of the other ones are always there.</param>
    [RequiresUnreferencedCode("Resolves parameter strategies by Type, which may be trimmed.")]
    internal static string BuildFailureMessage(TestRunResult result, ParameterInfo[] parameters, bool withStackTrace = true)
    {
        return CounterexampleFormatter.FormatAll(
            result,
            first => DescribeFailure(first, parameters, withStackTrace),
            other => DescribeFailure(other, parameters, withStackTrace: true, withInner: true),
            withStackTrace ? null : "The stack trace below is from failure 1.");
    }

    [RequiresUnreferencedCode("Resolves parameter strategies by Type, which may be trimmed.")]
    private static string DescribeFailure(TestRunResult result, ParameterInfo[] parameters, bool withStackTrace, bool withInner = false)
    {
        StringBuilder sb = new(CounterexampleFormatter.Format(
            Replay(result.Counterexample!, parameters),
            result.Seed,
            result.ExampleCount,
            result.ShrinkCount,
            result.TargetingScores,
            explanation: result.Explanation));
        CounterexampleFormatter.AppendFailure(sb, result);
        if (withStackTrace)
        {
            CounterexampleFormatter.AppendTrace(sb, result.FailureStackTrace);
        }

        if (withInner)
        {
            CounterexampleFormatter.AppendInner(sb, result.Failure!);
        }

        if (result.ShrinkCount > 0 && result.OriginalCounterexample is { } original && parameters.Length > 0)
        {
            CounterexampleFormatter.AppendOriginal(sb, Replay(original, parameters));
        }

        return sb.ToString();
    }

    /// <summary>Shows the arguments of an example, and how to reproduce it.</summary>
    [RequiresUnreferencedCode("Resolves parameter strategies by Type, which may be trimmed.")]
    internal static string DescribeExample(IReadOnlyList<IRNode> nodes, ulong? seed, ParameterInfo[] parameters)
    {
        return CounterexampleFormatter.FormatExample(Replay(nodes, parameters), seed);
    }

    /// <summary>Generates the arguments of a failing example again.</summary>
    [RequiresUnreferencedCode("Resolves parameter strategies by Type, which may be trimmed.")]
    internal static List<(string Name, object Value)> Replay(IReadOnlyList<IRNode> nodes, ParameterInfo[] parameters)
    {
        return FailedValue.Replay(nodes, parameters.Select(static p =>
            (p.Name!, (Func<ConjectureData, object?>)(data => SharedParameterStrategyResolver.Resolve([p], data)[0]))));
    }

    internal static string BuildExampleFailureMessage(object?[] arguments, ParameterInfo[] parameters, Exception failure)
    {
        // A wrong limit of Property.Label is not the example's fault.
        return failure is ConjectureException { InnerException: ArgumentOutOfRangeException { ParamName: "atLeast" or "atMost" } }
            ? failure.Message
            : CounterexampleFormatter.FormatExplicit(parameters.Zip(arguments, static (p, a) => (p.Name!, a)), failure);
    }

    internal static bool IsAsyncReturnType(Type returnType)
    {
        return returnType == typeof(Task)
            || returnType == typeof(ValueTask)
            || (returnType.IsGenericType && returnType.GetGenericTypeDefinition() == typeof(Task<>))
            || IsGenericValueTask(returnType);
    }

    internal static bool ReturnsBool(Type returnType)
    {
        return returnType == typeof(bool)
            || returnType == typeof(Task<bool>)
            || returnType == typeof(ValueTask<bool>);
    }

    /// <summary>Invokes a sync or async property and throws if it throws or its result is <see langword="false"/>.</summary>
    [RequiresUnreferencedCode("Awaits ValueTask<T> results via reflection; not trim-safe.")]
    internal static async Task InvokeAsync(MethodInfo method, object? instance, object?[] args)
    {
        var returnVal = InvokeUnwrapped(method, instance, args);
        switch (returnVal)
        {
            case Task<bool> task:
                ThrowIfFalse(await task);
                break;
            case Task task:
                await task;
                break;
            case ValueTask<bool> valueTask:
                ThrowIfFalse(await valueTask);
                break;
            case ValueTask valueTask:
                await valueTask;
                break;
            case not null when IsGenericValueTask(returnVal.GetType()):
                await ToTask(returnVal);
                break;
            default:
                ThrowIfFalse(returnVal);
                break;
        }
    }

    private static object? InvokeUnwrapped(MethodInfo method, object? instance, object?[] args)
    {
        try
        {
            return method.Invoke(instance, args);
        }
        catch (TargetInvocationException ex) when (ex.InnerException is not null)
        {
            ExceptionDispatchInfo.Capture(ex.InnerException).Throw();
            throw;
        }
    }

    internal static void ThrowIfFalse(object? returnVal)
    {
        if (returnVal is false)
        {
            InvalidOperationException failure = new("The property returned false.");
            ReturnedFalse.Add(failure, null);
            throw failure;
        }
    }

    /// <summary>Whether <paramref name="failure"/> stands for a property that returned <see langword="false"/>, and threw nothing itself.</summary>
    internal static bool IsReturnedFalse(Exception failure)
    {
        return ReturnedFalse.TryGetValue(failure, out _);
    }

    private static bool IsGenericValueTask(Type type)
    {
        return type.IsGenericType && type.GetGenericTypeDefinition() == typeof(ValueTask<>);
    }

    [RequiresUnreferencedCode("Calls ValueTask<T>.AsTask via reflection; not trim-safe.")]
    private static Task ToTask(object genericValueTask)
    {
        var asTask = genericValueTask.GetType().GetMethod(nameof(ValueTask<>.AsTask))!;
        return (Task)asTask.Invoke(genericValueTask, null)!;
    }
}