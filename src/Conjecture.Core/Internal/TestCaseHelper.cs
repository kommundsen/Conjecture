// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using System.Runtime.ExceptionServices;
using System.Text;

namespace Conjecture.Internal;

internal static class TestCaseHelper
{
    [RequiresUnreferencedCode("Accesses type and parameter metadata via reflection; not trim-safe.")]
    internal static string ComputeTestId(MethodInfo method)
    {
        StringBuilder sb = new();
        sb.Append(method.DeclaringType?.FullName ?? method.DeclaringType?.Name ?? "Unknown");
        sb.Append('.');
        sb.Append(method.Name);
        sb.Append('(');
        var parameters = method.GetParameters();
        for (var i = 0; i < parameters.Length; i++)
        {
            if (i > 0) { sb.Append(','); }
            sb.Append(parameters[i].ParameterType.FullName ?? parameters[i].ParameterType.Name);
        }

        sb.Append(')');
        return TestIdHasher.Hash(sb.ToString());
    }

    [RequiresUnreferencedCode("Resolves parameter strategies by Type, which may be trimmed.")]
    internal static string BuildFailureMessage(TestRunResult result, ParameterInfo[] parameters, bool withStackTrace = true)
    {
        var shrunkPairs = ResolvePairs(result.Counterexample!);
        var message = result.OriginalCounterexample is not null
            ? CounterexampleFormatter.Format(ResolvePairs(result.OriginalCounterexample), shrunkPairs, result.Seed, result.ExampleCount, result.ShrinkCount, result.TargetingScores)
            : CounterexampleFormatter.Format(shrunkPairs, result.Seed, result.ExampleCount, result.ShrinkCount, result.TargetingScores);
        StringBuilder sb = new(message);
        CounterexampleFormatter.AppendFailure(sb, result);
        var trimmedTrace = withStackTrace ? StackTraceTrimmer.Trim(result.FailureStackTrace) : "";
        if (trimmedTrace.Length > 0)
        {
            sb.AppendLine().Append(trimmedTrace);
        }

        return sb.ToString();

        IEnumerable<(string name, object value)> ResolvePairs(IReadOnlyList<IRNode> nodes)
        {
            var replay = ConjectureData.ForRecord(nodes);
            var values = SharedParameterStrategyResolver.Resolve(parameters, replay);
            return parameters.Zip(values, (p, v) => (p.Name!, (object)v!));
        }
    }

    internal static void ValidateSampleArgs(SampleAttribute sample, ParameterInfo[] parameters)
    {
        if (sample.Arguments.Length != parameters.Length)
        {
            throw new ArgumentException(
                $"[Sample] provides {sample.Arguments.Length} argument(s) but the method expects {parameters.Length}.");
        }
    }

    internal static string BuildSampleFailureMessage(SampleAttribute sample, ParameterInfo[] parameters, Exception failure)
    {
        IEnumerable<(string name, object? value)> pairs = parameters.Zip(sample.Arguments, (p, a) => (p.Name!, a));
        return CounterexampleFormatter.FormatExplicit(pairs, failure);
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

    internal static void InvokeSync(MethodInfo method, object? instance, object[] args)
    {
        ThrowIfFalse(InvokeUnwrapped(method, instance, args));
    }

    /// <summary>Invokes a sync or async property and throws if it throws or its result is <see langword="false"/>.</summary>
    [RequiresUnreferencedCode("Awaits ValueTask<T> results via reflection; not trim-safe.")]
    internal static async Task InvokeAsync(MethodInfo method, object? instance, object[] args)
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

    private static object? InvokeUnwrapped(MethodInfo method, object? instance, object[] args)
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
            throw new InvalidOperationException("The property returned false.");
        }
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