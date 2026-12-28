// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Diagnostics.CodeAnalysis;
using System.Reflection;

namespace Conjecture.Internal;

/// <summary>Implements an interface. Each call to a method can fail, and then goes to the real object.</summary>
[UnconditionalSuppressMessage("Trimming", "IL2026", Justification = "Only Create makes one, and it has the warning.")]
[UnconditionalSuppressMessage("Trimming", "IL2060", Justification = "Only Create makes one, and it has the warning.")]
[UnconditionalSuppressMessage("AOT", "IL3050", Justification = "Only Create makes one, and it has the warning.")]
internal class FaultyProxy : DispatchProxy
{
    private Faults faults = null!;
    private FaultyObjects objects = null!;

    internal object Inner { get; private set; } = null!;

    [RequiresUnreferencedCode("Implements an interface while the test runs, and its members may be trimmed.")]
    [RequiresDynamicCode("Implements an interface while the test runs.")]
    internal static object Create(Type type, object inner, Faults faults, FaultyObjects objects)
    {
        var proxy = (FaultyProxy)Create(type, typeof(FaultyProxy));
        proxy.Inner = inner;
        proxy.faults = faults;
        proxy.objects = objects;
        return proxy;
    }

    protected override object? Invoke(MethodInfo? targetMethod, object?[]? args)
    {
        var method = targetMethod!;

        // The real object may cast an argument to its own class, as a database does with its transaction.
        for (var i = 0; i < args?.Length; i++)
        {
            args[i] = FaultyObjects.Unwrap(args[i]);
        }

        // Hardly any code can handle a failure while it closes something, and properties aren't expected to fail.
        if (method.Name is "Dispose" or "DisposeAsync" or "Close" or "CloseAsync")
        {
            objects.MarkDisposed(Inner);
            return Call(method, args);
        }

        if (method.IsSpecialName)
        {
            return objects.WrapAnswer(method.ReturnType, Call(method, args), call: null);
        }

        var name = $"{TypeName.Of(method.DeclaringType!)}.{method.Name}";
        var type = method.ReturnType;
        if (type == typeof(Task))
        {
            return CallAsync<object?>(name, async () =>
            {
                await (Task)Call(method, args)!;
                return null;
            });
        }

        if (type == typeof(ValueTask))
        {
            return new ValueTask(CallAsync<object?>(name, async () =>
            {
                await (ValueTask)Call(method, args)!;
                return null;
            }));
        }

        if (type.IsGenericType && type.GetGenericTypeDefinition() is var definition && (definition == typeof(Task<>) || definition == typeof(ValueTask<>)))
        {
            return typeof(FaultyProxy)
                .GetMethod(definition == typeof(Task<>) ? nameof(CallTask) : nameof(CallValueTask), BindingFlags.Instance | BindingFlags.NonPublic)!
                .MakeGenericMethod(type.GenericTypeArguments)
                .Invoke(this, [name, method, args]);
        }

        var isLate = faults.Before(name);
        var answer = Call(method, args);
        if (isLate)
        {
            faults.After();
        }

        return objects.WrapAnswer(type, answer, name);
    }

    private Task<T> CallTask<T>(string name, MethodInfo method, object?[]? args)
    {
        return CallAsync(name, () => (Task<T>)Call(method, args)!);
    }

    private ValueTask<T> CallValueTask<T>(string name, MethodInfo method, object?[]? args)
    {
        return new(CallAsync(name, () => ((ValueTask<T>)Call(method, args)!).AsTask()));
    }

    private async Task<T> CallAsync<T>(string name, Func<Task<T>> call)
    {
        var isLate = faults.Before(name);
        var answer = await call();
        if (isLate)
        {
            faults.After();
        }

        return (T)objects.WrapAnswer(typeof(T), answer, name)!;
    }

    private object? Call(MethodInfo method, object?[]? args)
    {
        return method.Invoke(Inner, BindingFlags.DoNotWrapExceptions, null, args, null);
    }
}
