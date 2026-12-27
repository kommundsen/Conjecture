// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Collections.Concurrent;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Numerics;
using System.Reflection;

namespace Conjecture.Internal;

internal static class SharedParameterStrategyResolver
{
    private static readonly Type OpenFromAttribute = typeof(FromAttribute<>).GetGenericTypeDefinition();
    private static readonly ConcurrentDictionary<ParameterInfo, IGeneratableStrategy?> Limited = new();
    private static readonly Type OpenStrategyProvider = typeof(IStrategyProvider<>);
    private static readonly MethodInfo GenerateFromProviderOpenMethod =
        typeof(SharedParameterStrategyResolver)
            .GetMethod(nameof(GenerateFromProvider), BindingFlags.NonPublic | BindingFlags.Static)!;

    [RequiresUnreferencedCode("Accesses parameter type metadata via reflection; not trim-safe.")]
    [RequiresDynamicCode("Uses MakeGenericMethod for typed strategy dispatch; not NativeAOT-safe.")]
    internal static object[] Resolve(ParameterInfo[] parameters, ConjectureData data)
    {
        var args = new object[parameters.Length];
        if (parameters.Length > 0 && parameters[0].Member is MethodBase test)
        {
            data.UseConstantsOf(test);
        }

        for (var i = 0; i < parameters.Length; i++)
        {
            data.StartArgument();
            var found = TryGenerateFromAttribute(parameters[i], data, out var value)
                || TryGenerateFromMethod(parameters[i], data, out value);
            var strategy = found ? null : Limited.GetOrAdd(parameters[i], FromLimits) ?? TypeStrategies.For(parameters[i].ParameterType);
            args[i] = (strategy is null ? value : strategy.GenerateBoxed(data))!;
            data.EndArgument(args[i]);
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

    /// <summary>
    /// The strategy for a parameter with <c>[StrategyRange]</c>, <c>[StrategyStringLength]</c> or <c>[StrategyRegex]</c>.
    /// <c>StrategyEmitter</c> does the same for the members of a type with <c>[GenerateStrategy]</c>.
    /// </summary>
    private static IGeneratableStrategy? FromLimits(ParameterInfo parameter)
    {
        var type = parameter.ParameterType;
        if (parameter.GetCustomAttribute<StrategyRangeAttribute>() is { } range)
        {
            return FromRange(type, range.Min, range.Max) ?? throw WrongType("StrategyRange", "a number");
        }

        if (parameter.GetCustomAttribute<StrategyRegexAttribute>() is { } regex)
        {
            return type == typeof(string) ? Strategy.Matching(regex.Pattern) : throw WrongType("StrategyRegex", "a string");
        }

        if (parameter.GetCustomAttribute<StrategyStringLengthAttribute>() is { } length)
        {
            return type == typeof(string)
                ? Strategy.Strings(length.MinLength, length.MaxLength)
                : throw WrongType("StrategyStringLength", "a string");
        }

        return null;

        InvalidOperationException WrongType(string attribute, string expected)
        {
            return new($"[{attribute}] needs {expected}, but parameter '{parameter.Name}' has type '{type.Name}'.");
        }
    }

    private static IGeneratableStrategy? FromRange(Type type, double min, double max)
    {
        return Type.GetTypeCode(type) switch
        {
            _ when type.IsEnum => null,
            TypeCode.SByte => Integers<sbyte>(),
            TypeCode.Byte => Integers<byte>(),
            TypeCode.Int16 => Integers<short>(),
            TypeCode.UInt16 => Integers<ushort>(),
            TypeCode.Int32 => Integers<int>(),
            TypeCode.UInt32 => Integers<uint>(),
            TypeCode.Int64 => Integers<long>(),
            TypeCode.UInt64 => Integers<ulong>(),
            TypeCode.Single => Strategy.Floats((float)min, (float)max),
            TypeCode.Double => Strategy.Doubles(min, max),
            TypeCode.Decimal => Strategy.Decimals(ToDecimal(min), ToDecimal(max)),
            _ => null,
        };

        IGeneratableStrategy Integers<T>()
            where T : IBinaryInteger<T>, IMinMaxValue<T>
        {
            return Strategy.Integers(T.CreateSaturating(Math.Ceiling(min)), T.CreateSaturating(Math.Floor(max)));
        }

        // A cast rounds to 15 digits.
        static decimal ToDecimal(double value)
        {
            return decimal.Parse(value.ToString("R", CultureInfo.InvariantCulture), NumberStyles.Float, CultureInfo.InvariantCulture);
        }
    }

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
}