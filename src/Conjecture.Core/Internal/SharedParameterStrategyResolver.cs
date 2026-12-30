// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Collections.Concurrent;
using System.Diagnostics.CodeAnalysis;
using System.Reflection;
using System.Runtime.CompilerServices;

namespace Conjecture.Internal;

internal static class SharedParameterStrategyResolver
{
    private static readonly Type OpenFromAttribute = typeof(FromAttribute<>).GetGenericTypeDefinition();
    private static readonly ConcurrentDictionary<ParameterInfo, IGeneratableStrategy?> Limited = new();
    private static readonly ConcurrentDictionary<ParameterInfo, TupleNames?> Names = new();
    private static readonly Type OpenStrategyProvider = typeof(IStrategyProvider<>);
    [RequiresUnreferencedCode("Accesses parameter type metadata via reflection; not trim-safe.")]
    [RequiresDynamicCode("Uses MakeGenericMethod for typed strategy dispatch; not NativeAOT-safe.")]
    internal static object[] Resolve(ParameterInfo[] parameters, ConjectureData data)
    {
        var args = new object[parameters.Length];
        for (var i = 0; i < parameters.Length; i++)
        {
            data.StartArgument();
            args[i] = FindStrategy(parameters[i]).GenerateBoxed(data)!;
            data.EndArgument(parameters[i].Name!, args[i], Names.GetOrAdd(parameters[i], static p => TupleNames.Of(p, p.ParameterType)));
        }

        data.NoteInput();
        return args;
    }

    /// <summary>Finds the strategy for a parameter. If there is none, the test is wrong, and no example is to blame.</summary>
    [RequiresUnreferencedCode("Accesses parameter type metadata via reflection; not trim-safe.")]
    [RequiresDynamicCode("Uses MakeGenericMethod for typed strategy dispatch; not NativeAOT-safe.")]
    private static IGeneratableStrategy FindStrategy(ParameterInfo parameter)
    {
        try
        {
            RegisterStrategies(parameter.Member);
            return !Limited.ContainsKey(parameter) && Choosers(parameter) is [var first, var second, ..]
                ? throw new InvalidOperationException($"[{first}] and [{second}] both choose its values. Use one of them.")
                : FromProvider(parameter)
                    ?? FromMethod(parameter)
                    ?? Limited.GetOrAdd(parameter, FromLimits)
                    ?? TypeStrategies.For(parameter.ParameterType);
        }
        catch (Exception ex) when (ex is not (ConjectureException or UnsatisfiedAssumptionException))
        {
            // Generated code has its strategies in static fields.
            var cause = ex is TypeInitializationException { InnerException: { } inner } ? inner : ex;
            throw new ConjectureException($"Parameter '{parameter.Name}' has no strategy. {cause.Message}", cause);
        }
    }

    /// <summary>
    /// Runs the module initializers of the test project, which register its strategies. .NET only runs them before the first code of the
    /// project, and that can be the test itself: MSTest makes the test class after this, and a static test has none.
    /// </summary>
    private static void RegisterStrategies(MemberInfo test)
    {
        RuntimeHelpers.RunModuleConstructor(test.Module.ModuleHandle);

        // An inherited test can be in another project than the test class.
        if (test.ReflectedType is { } testClass)
        {
            RuntimeHelpers.RunModuleConstructor(testClass.Module.ModuleHandle);
        }
    }

    /// <summary>The attributes that say which values a parameter gets. <c>CON115Analyzer</c> has the same list.</summary>
    private static List<string> Choosers(ParameterInfo parameter)
    {
        return
        [
            .. parameter.GetCustomAttributes()
                .Where(static a => a is FromMethodAttribute or StrategyRangeAttribute or StrategyRegexAttribute or StrategyStringLengthAttribute or StrategySizeAttribute
                    || (a.GetType().IsGenericType && a.GetType().GetGenericTypeDefinition() == OpenFromAttribute))
                .Select(static a => a.GetType().Name.Split('`')[0].Replace("Attribute", "", StringComparison.Ordinal)),
        ];
    }

    [RequiresUnreferencedCode("Accesses provider type interfaces via reflection.")]
    [RequiresDynamicCode("Calls MakeGenericMethod to construct typed generate helper.")]
    private static IGeneratableStrategy? FromProvider(ParameterInfo parameter)
    {
        var attribute = parameter.GetCustomAttributes()
            .Select(static a => a.GetType())
            .FirstOrDefault(static t => t.IsGenericType && t.GetGenericTypeDefinition() == OpenFromAttribute);
        if (attribute is null)
        {
            return null;
        }

        var providerType = attribute.GetGenericArguments()[0];
        var name = $"[From<{TypeName.Of(providerType)}>]";
        var given = providerType.GetInterfaces()
            .Where(static i => i.IsGenericType && i.GetGenericTypeDefinition() == OpenStrategyProvider)
            .Select(static i => i.GetGenericArguments()[0])
            .ToList();
        return given.Count == 0 ? throw new InvalidOperationException($"{name} doesn't implement IStrategyProvider<T>.")
            : !given.Contains(parameter.ParameterType) ? throw new InvalidOperationException(
                $"{name} gives {TypeName.Of(given[0])}, but the parameter is {TypeName.Of(parameter.ParameterType)}.")
            : (IGeneratableStrategy?)InvokeStatic(
                typeof(SharedParameterStrategyResolver)
                    .GetMethod(nameof(CreateFromProvider), BindingFlags.NonPublic | BindingFlags.Static)!
                    .MakeGenericMethod(providerType, parameter.ParameterType))
                ?? throw new InvalidOperationException($"{name} gives null instead of a strategy.");
    }

    [RequiresUnreferencedCode("Accesses declaring type methods via reflection.")]
    [RequiresDynamicCode("Calls MakeGenericType to know the type of the strategy.")]
    private static IGeneratableStrategy? FromMethod(ParameterInfo parameter)
    {
        if (parameter.GetCustomAttribute<FromMethodAttribute>() is not { } attribute)
        {
            return null;
        }

        var name = $"[FromMethod(\"{attribute.MethodName}\")]";
        var method = NamedMethod.Find(parameter.Member.DeclaringType, attribute.MethodName, name);
        return !method.ReturnType.IsAssignableTo(typeof(Strategy<>).MakeGenericType(parameter.ParameterType)) ? throw new InvalidOperationException(
                $"{name} gives {TypeName.Of(method.ReturnType)}, but the parameter needs Strategy<{TypeName.Of(parameter.ParameterType)}>.")
            : (IGeneratableStrategy?)InvokeStatic(method)
                ?? throw new InvalidOperationException($"{name} gives null instead of a strategy.");
    }

    /// <summary>
    /// The strategy for a parameter with <c>[StrategyRange]</c>, <c>[StrategyStringLength]</c>, <c>[StrategyRegex]</c> or <c>[StrategySize]</c>.
    /// <c>StrategyEmitter</c> does the same for the members of a type with <c>[GenerateStrategy]</c>.
    /// </summary>
    [RequiresUnreferencedCode("Finds the strategy for the items of a collection via reflection.")]
    [RequiresDynamicCode("Calls MakeGenericMethod for a nullable type or a collection.")]
    private static IGeneratableStrategy? FromLimits(ParameterInfo parameter)
    {
        var type = parameter.ParameterType;
        return parameter switch
        {
            _ when parameter.GetCustomAttribute<StrategyRangeAttribute>() is { } range =>
                FromRange(type, range.Min, range.Max) ?? throw WrongType("StrategyRange", "a number, date or time"),
            _ when parameter.GetCustomAttribute<StrategyRegexAttribute>() is { } regex => type == typeof(string)
                ? Strategy.Matching(regex.Pattern, new() { UnicodeCoverage = regex.UnicodeCoverage })
                : throw WrongType("StrategyRegex", "a string"),
            _ when parameter.GetCustomAttribute<StrategyStringLengthAttribute>() is { } length => type == typeof(string)
                ? Strategy.Strings(length.MinLength, length.MaxLength)
                : throw WrongType("StrategyStringLength", "a string"),
            _ when parameter.GetCustomAttribute<StrategySizeAttribute>() is { } size =>
                TypeStrategies.OfSize(type, size.MinSize, size.MaxSize) ?? throw WrongType("StrategySize", "an array, list, set or dictionary"),
            _ => null,
        };

        InvalidOperationException WrongType(string attribute, string expected)
        {
            return new($"[{attribute}] needs {expected}, but the parameter is {TypeName.Of(type)}.");
        }
    }

    [RequiresDynamicCode("Calls MakeGenericMethod for a nullable type.")]
    private static IGeneratableStrategy? FromRange(Type type, object min, object max)
    {
        return Nullable.GetUnderlyingType(type) is { } underlying
            ? RangeStrategies.For(underlying, min, max) is { } strategy
                ? (IGeneratableStrategy)InvokeStatic(
                    typeof(SharedParameterStrategyResolver)
                        .GetMethod(nameof(OrNull), BindingFlags.NonPublic | BindingFlags.Static)!
                        .MakeGenericMethod(underlying),
                    strategy)!
                : null
            : RangeStrategies.For(type, min, max);
    }

    // Keeps the exception type, because the runner tells a rejected example from a failed one by it.
    private static object? InvokeStatic(MethodInfo method, params object[] args)
    {
        return method.Invoke(null, BindingFlags.DoNotWrapExceptions, null, args, null);
    }

    private static Strategy<T?> OrNull<T>(IGeneratableStrategy strategy)
        where T : struct
    {
        return ((Strategy<T>)strategy).OrNull();
    }

    private static Strategy<T> CreateFromProvider<TProvider, T>()
        where TProvider : IStrategyProvider<T>, new()
    {
        return new TProvider().Create();
    }
}