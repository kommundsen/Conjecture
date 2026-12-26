// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Collections.Concurrent;
using System.Diagnostics.CodeAnalysis;
using System.Numerics;
using System.Reflection;
using System.Text;

using Conjecture.Generated;

namespace Conjecture.Internal;

internal static class SharedParameterStrategyResolver
{
    private static readonly Strategy<string> DefaultStrings = Strategy.Strings();
    private static readonly Type OpenFromAttribute = typeof(FromAttribute<>).GetGenericTypeDefinition();
    private static readonly Type OpenStrategyProvider = typeof(IStrategyProvider<>);
    private static readonly MethodInfo GenerateFromProviderOpenMethod =
        typeof(SharedParameterStrategyResolver)
            .GetMethod(nameof(GenerateFromProvider), BindingFlags.NonPublic | BindingFlags.Static)!;
    private static readonly MethodInfo GenerateBinaryIntegerOpenMethod =
        typeof(SharedParameterStrategyResolver)
            .GetMethod(nameof(GenerateBinaryInteger), BindingFlags.NonPublic | BindingFlags.Static)!;
    private static readonly ConcurrentDictionary<Type, MethodInfo?> StrategyProviderCache = new();
    private static readonly ConcurrentDictionary<Type, MethodInfo?> BinaryIntegerCache = new();

    [RequiresUnreferencedCode("Accesses parameter type metadata via reflection; not trim-safe.")]
    [RequiresDynamicCode("Uses MakeGenericMethod for typed strategy dispatch; not NativeAOT-safe.")]
    internal static object[] Resolve(ParameterInfo[] parameters, ConjectureData data)
    {
        var args = new object[parameters.Length];
        for (var i = 0; i < parameters.Length; i++)
        {
            var found = TryGenerateFromAttribute(parameters[i], data, out var value)
                || TryGenerateFromMethod(parameters[i], data, out value)
                || TryGenerateFromStrategyProvider(parameters[i], data, out value);
            args[i] = found ? value! : GenerateValue(parameters[i].ParameterType, data);
        }
        return args;
    }

    [RequiresUnreferencedCode("Accesses provider type interfaces via reflection.")]
    [RequiresDynamicCode("Calls MakeGenericMethod to construct typed generate helper.")]
    private static bool TryGenerateFromAttribute(ParameterInfo parameter, ConjectureData data, out object? value)
    {
        foreach (var attr in parameter.GetCustomAttributes())
        {
            var attrType = attr.GetType();
            if (!attrType.IsGenericType || attrType.GetGenericTypeDefinition() != OpenFromAttribute)
            {
                continue;
            }

            var providerType = attrType.GetGenericArguments()[0];
            var providerInterface = providerType.GetInterfaces()
                .FirstOrDefault(i => i.IsGenericType && i.GetGenericTypeDefinition() == OpenStrategyProvider);

            if (providerInterface is null)
            {
                throw new InvalidOperationException(
                    $"Provider '{providerType.Name}' does not implement IStrategyProvider<T>.");
            }

            var strategyValueType = providerInterface.GetGenericArguments()[0];
            if (strategyValueType != parameter.ParameterType)
            {
                throw new InvalidOperationException(
                    $"Provider '{providerType.Name}' generates '{strategyValueType.Name}' " +
                    $"but parameter '{parameter.Name}' has type '{parameter.ParameterType.Name}'.");
            }

            var drawMethod = GenerateFromProviderOpenMethod.MakeGenericMethod(providerType, strategyValueType);
            value = InvokeStatic(drawMethod, data);
            return true;
        }

        value = null;
        return false;
    }

    [RequiresUnreferencedCode("Accesses declaring type methods via reflection.")]
    [RequiresDynamicCode("Calls MakeGenericMethod to construct typed generate helper.")]
    private static bool TryGenerateFromMethod(ParameterInfo parameter, ConjectureData data, out object? value)
    {
        var attr = parameter.GetCustomAttribute<FromMethodAttribute>();
        if (attr is null)
        {
            value = null;
            return false;
        }

        var declaringType = parameter.Member.DeclaringType
            ?? throw new InvalidOperationException(
                $"[FromMethod] on parameter '{parameter.Name}' could not resolve its declaring type.");

        var method = declaringType.GetMethod(
            attr.MethodName,
            BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Static | BindingFlags.Instance);

        if (method is null)
        {
            throw new InvalidOperationException(
                $"Method '{attr.MethodName}' not found on '{declaringType.Name}'.");
        }

        if (!method.IsStatic)
        {
            throw new InvalidOperationException(
                $"Method '{attr.MethodName}' on '{declaringType.Name}' must be static.");
        }

        var expectedStrategyType = typeof(Strategy<>).MakeGenericType(parameter.ParameterType);
        if (!method.ReturnType.IsAssignableTo(expectedStrategyType))
        {
            throw new InvalidOperationException(
                $"Method '{attr.MethodName}' returns '{method.ReturnType.Name}' " +
                $"but must return Strategy<{parameter.ParameterType.Name}>.");
        }

        var drawMethod = typeof(SharedParameterStrategyResolver)
            .GetMethod(nameof(GenerateFromMethod), BindingFlags.NonPublic | BindingFlags.Static)!
            .MakeGenericMethod(parameter.ParameterType);

        value = InvokeStatic(drawMethod, method, data);
        return true;
    }

    [RequiresUnreferencedCode("Scans loaded assemblies for provider types by name; not trim-safe.")]
    [RequiresDynamicCode("Calls MakeGenericMethod to construct typed generate helper.")]
    private static bool TryGenerateFromStrategyProvider(ParameterInfo parameter, ConjectureData data, out object? value)
    {
        // Check the source-generated AOT-safe registry first.
        if (StrategyRegistry.TryGenerateParameter(parameter.ParameterType, data, out value))
        {
            return true;
        }

        var paramType = parameter.ParameterType;
        var drawMethod = StrategyProviderCache.GetOrAdd(paramType, FindProviderGenerateMethod);
        if (drawMethod is null)
        {
            return false;
        }

        value = InvokeStatic(drawMethod, data);
        return true;
    }

    [RequiresUnreferencedCode("Scans loaded assemblies for provider types by name; not trim-safe.")]
    [RequiresDynamicCode("Calls MakeGenericMethod to construct typed generate helper.")]
    private static MethodInfo? FindProviderGenerateMethod(Type paramType) =>
        StrategyProviderScanner.FindGenerateMethod(paramType, GenerateFromProviderOpenMethod);

    // Keeps the exception type, because the runner tells a rejected example from a failed one by it.
    private static object? InvokeStatic(MethodInfo method, params object[] args)
    {
        return method.Invoke(null, BindingFlags.DoNotWrapExceptions, null, args, null);
    }

    private static object GenerateFromMethod<T>(MethodInfo method, ConjectureData data)
    {
        var strategy = (Strategy<T>)InvokeStatic(method)!;
        return strategy.Generate(data)!;
    }

    private static object GenerateFromProvider<TProvider, T>(ConjectureData data)
        where TProvider : IStrategyProvider<T>, new()
    {
        TProvider provider = new();
        var strategy = provider.Create();
        return strategy.Generate(data)!;
    }

    [RequiresUnreferencedCode("Accesses parameter type metadata via reflection; not trim-safe.")]
    [RequiresDynamicCode("Uses MakeGenericMethod for typed strategy dispatch; not NativeAOT-safe.")]
    internal static object GenerateValueForDefault(Type type, ConjectureData data) =>
        GenerateValue(type, data);

    private static object GenerateValue(Type type, ConjectureData data)
    {
        return type switch
        {
            _ when type == typeof(int) => Strategy.Integers<int>().Generate(data),
            _ when type == typeof(long) => Strategy.Integers<long>().Generate(data),
            _ when type == typeof(byte) => Strategy.Integers<byte>().Generate(data),
            _ when type == typeof(uint) => Strategy.Integers<uint>().Generate(data),
            _ when type == typeof(ulong) => Strategy.Integers<ulong>().Generate(data),
            _ when type == typeof(ushort) => Strategy.Integers<ushort>().Generate(data),
            _ when type == typeof(short) => Strategy.Integers<short>().Generate(data),
            _ when type == typeof(sbyte) => Strategy.Integers<sbyte>().Generate(data),
            _ when type == typeof(bool) => Strategy.Booleans().Generate(data),
            _ when type == typeof(string) => DefaultStrings.Generate(data),
            _ when type == typeof(float) => Strategy.Floats().Generate(data),
            _ when type == typeof(double) => Strategy.Doubles().Generate(data),
            _ when type == typeof(Half) => Strategy.Halves().Generate(data),
            _ when type == typeof(List<int>) => Strategy.Lists(Strategy.Integers<int>()).Generate(data),
            _ when type == typeof(byte[]) => Strategy.Arrays(Strategy.Integers<byte>(), 0, 32).Generate(data),
            _ when type == typeof(int[]) => Strategy.Arrays(Strategy.Integers<int>(), 0, 32).Generate(data),
            _ when type == typeof(string[]) => Strategy.Arrays(DefaultStrings, 0, 16).Generate(data),
            _ when type == typeof(DateTimeOffset) => Strategy.DateTimeOffsets().Generate(data),
            _ when type == typeof(TimeSpan) => Strategy.TimeSpans().Generate(data),
            _ when type == typeof(DateOnly) => Strategy.DateOnlyValues().Generate(data),
            _ when type == typeof(TimeOnly) => Strategy.TimeOnlyValues().Generate(data),
            _ when type == typeof(Rune) => Strategy.Runes().Generate(data),
            _ when type == typeof(Index) => Strategy.Indices().Generate(data),
            _ when type == typeof(Range) => Strategy.Ranges().Generate(data),
            { IsEnum: true } => GenerateEnum(type, data),
            _ when Nullable.GetUnderlyingType(type) is { } u
                                             => data.NextInteger(0, 9) == 0 ? null! : GenerateValue(u, data),
            _ when TryGenerateBinaryInteger(type, data) is { } v => v,
            _ => throw new NotSupportedException($"No strategy registered for parameter type '{type.FullName}'.")
        };
    }

    private static object? TryGenerateBinaryInteger(Type type, ConjectureData data)
    {
        var method = BinaryIntegerCache.GetOrAdd(type, FindBinaryIntegerGenerator);
        if (method is null)
        {
            return null;
        }

        return InvokeStatic(method, data);
    }

    [UnconditionalSuppressMessage("Trimming", "IL2055", Justification = "Reflective IBinaryInteger fallback is annotated as not trim-safe at the entry point.")]
    [UnconditionalSuppressMessage("Trimming", "IL2060", Justification = "Reflective IBinaryInteger fallback is annotated as not trim-safe at the entry point.")]
    [UnconditionalSuppressMessage("Trimming", "IL2070", Justification = "Reflective IBinaryInteger fallback is annotated as not trim-safe at the entry point.")]
    [UnconditionalSuppressMessage("Trimming", "IL3050", Justification = "Reflective IBinaryInteger fallback is annotated as not AOT-safe at the entry point.")]
    private static MethodInfo? FindBinaryIntegerGenerator(Type type)
    {
        if (!type.IsValueType)
        {
            return null;
        }

        var implementsBinaryInteger = false;
        var implementsMinMaxValue = false;
        foreach (var iface in type.GetInterfaces())
        {
            if (!iface.IsGenericType) { continue; }
            var def = iface.GetGenericTypeDefinition();
            if (def == typeof(IBinaryInteger<>) && iface.GetGenericArguments()[0] == type)
            {
                implementsBinaryInteger = true;
            }
            else if (def == typeof(IMinMaxValue<>) && iface.GetGenericArguments()[0] == type)
            {
                implementsMinMaxValue = true;
            }
        }

        if (!implementsBinaryInteger || !implementsMinMaxValue)
        {
            return null;
        }

        return GenerateBinaryIntegerOpenMethod.MakeGenericMethod(type);
    }

    private static object GenerateBinaryInteger<T>(ConjectureData data)
        where T : IBinaryInteger<T>, IMinMaxValue<T>
    {
        return Strategy.Integers<T>().Generate(data)!;
    }

    private static object GenerateEnum(Type type, ConjectureData data)
    {
        var values = Enum.GetValues(type);
        var idx = (int)data.NextInteger(0, (ulong)(values.Length - 1));
        return values.GetValue(idx)!;
    }

    internal static Strategy<T> GetDefault<T>() => DefaultStrategyCache<T>.Instance;

    private static class DefaultStrategyCache<T>
    {
        internal static readonly DefaultStrategy<T> Instance = new();
    }
}