// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;
using System.Text;

using Conjecture;
using Conjecture.Internal;

namespace Conjecture.Generated;

/// <summary>
/// AOT-safe registry for <see cref="IStrategyProvider"/> factories populated by the
/// <c>GenerateForGenerator</c> source generator via <c>[ModuleInitializer]</c>.
/// Must be <see langword="public"/> so generated code in user assemblies can register types.
/// </summary>
[EditorBrowsable(EditorBrowsableState.Never)]
public static class StrategyRegistry
{
    private static readonly ConcurrentDictionary<Type, Func<IStrategyProvider>> Providers = InitProviders();

    private static readonly ConcurrentDictionary<Type, Func<object, object>> OverrideProviders = new();

    private static readonly ConcurrentDictionary<Type, Func<IStrategyProvider>> DefaultProviders = new();

    private static readonly AsyncLocal<IGenerationContext?> Context = new();

    private static Func<Type, object?>? parameterResolver;

    [ThreadStatic]
    private static HashSet<Type>? defaultsInCreation;

    /// <summary>
    /// Registers built-in primitive types whose factory has no required arguments so
    /// <see cref="Strategy.For{T}()"/> works out of the box for those types without requiring
    /// <c>[GenerateStrategy]</c> decoration or source-generator output.
    /// <c>TypeStrategies</c> has the other built-in types.
    /// </summary>
    private static ConcurrentDictionary<Type, Func<IStrategyProvider>> InitProviders()
    {
        ConcurrentDictionary<Type, Func<IStrategyProvider>> dict = new();
        dict[typeof(Version)] = static () => new VersionStrategyProvider();
        dict[typeof(Half)] = static () => new HalfStrategyProvider();
        dict[typeof(Rune)] = static () => new RuneStrategyProvider();
        dict[typeof(Int128)] = static () => new Int128StrategyProvider();
        dict[typeof(UInt128)] = static () => new UInt128StrategyProvider();
        return dict;
    }

    static StrategyRegistry()
    {
        IPAddressStrategyRegistration.Register();
        IPEndPointStrategyRegistration.Register();
        UriStrategyRegistration.Register();
        MailAddressStrategyRegistration.Register();
    }

    private sealed class VersionStrategyProvider : IStrategyProvider<Version>
    {
        public Strategy<Version> Create() => Strategy.Versions();
    }

    private sealed class HalfStrategyProvider : IStrategyProvider<Half>
    {
        public Strategy<Half> Create() => Strategy.Halves();
    }

    private sealed class RuneStrategyProvider : IStrategyProvider<Rune>
    {
        public Strategy<Rune> Create() => Strategy.Runes();
    }

    private sealed class Int128StrategyProvider : IStrategyProvider<Int128>
    {
        public Strategy<Int128> Create() => Strategy.Integers<Int128>();
    }

    private sealed class UInt128StrategyProvider : IStrategyProvider<UInt128>
    {
        public Strategy<UInt128> Create() => Strategy.Integers<UInt128>();
    }

    /// <summary>Registers an override-aware <see cref="IStrategyProvider"/> for <paramref name="type"/>. Called by source-generated module initializers.</summary>
    public static void RegisterOverride(Type type, Func<object, object> factory)
    {
        OverrideProviders[type] = factory;
    }

    /// <summary>Registers an <see cref="IStrategyProvider"/> for <paramref name="type"/>. Called by source-generated module initializers.</summary>
    public static void Register(Type type, Func<IStrategyProvider> factory)
    {
        Providers[type] = factory;
        ResetStrategies();
    }

    /// <summary>Registers a provider with <c>[DefaultStrategy]</c>, which wins over every other one for <paramref name="type"/>. Called by source-generated module initializers.</summary>
    public static void RegisterDefault(Type type, Func<IStrategyProvider> factory)
    {
        DefaultProviders[type] = factory;
        ResetStrategies();
    }

    /// <summary>Registers the resolver for <c>[PropertyTest]</c> parameters. Called by source-generated module initializers.</summary>
    /// <param name="resolver">Returns a boxed <see cref="Strategy{T}"/> for the given type, or <see langword="null"/> if unsupported.</param>
    public static void RegisterParameterResolver(Func<Type, object?> resolver)
    {
        parameterResolver = resolver;
        ResetStrategies();
    }

    /// <summary>The strategy for a member with <c>[StrategyRange]</c>. Called by source-generated providers.</summary>
    /// <param name="min">The inclusive lower bound, as the attribute has it.</param>
    /// <param name="max">The inclusive upper bound, as the attribute has it.</param>
    public static Strategy<T> InRange<T>(object min, object max)
    {
        return (Strategy<T>?)RangeStrategies.For(typeof(T), min, max)
            ?? throw new NotSupportedException($"[StrategyRange] doesn't work for {TypeName.Of(typeof(T))}.");
    }

    /// <summary>
    /// The strategy for a member with <c>[Range]</c> from <c>System.ComponentModel.DataAnnotations</c>. Its limits check a value, so they
    /// can be outside of the type, such as in <c>[Range(0, double.MaxValue)] decimal</c>. Called by source-generated providers.
    /// </summary>
    /// <param name="min">The inclusive lower bound, as the attribute has it.</param>
    /// <param name="max">The inclusive upper bound, as the attribute has it.</param>
    public static Strategy<T> InValidRange<T>(object min, object max)
    {
        return (Strategy<T>?)RangeStrategies.For(typeof(T), min, max, moveLimits: true)
            ?? throw new NotSupportedException($"[Range] doesn't work for {TypeName.Of(typeof(T))}.");
    }

    /// <summary>The strategy for a collection with <c>[StrategySize]</c>. Called by source-generated providers.</summary>
    /// <param name="minSize">The lowest number of items.</param>
    /// <param name="maxSize">The highest number of items.</param>
    [UnconditionalSuppressMessage("Trimming", "IL2026", Justification = "The caller names T, as in Strategy.For.")]
    [UnconditionalSuppressMessage("AOT", "IL3050", Justification = "Collections of simple types don't use this. The rest fail with a clear exception.")]
    public static Strategy<T> OfSize<T>(int minSize, int maxSize)
    {
        return (Strategy<T>?)TypeStrategies.OfSize(typeof(T), minSize, maxSize)
            ?? throw new NotSupportedException($"[StrategySize] doesn't work for {TypeName.Of(typeof(T))}.");
    }

    /// <summary>The strategy for a member that can contain the type it is in. Called by source-generated providers.</summary>
    /// <param name="strategy">Gives the strategy for a value that can go deeper.</param>
    /// <param name="end">Gives the strategy for a value that ends as soon as it can.</param>
    public static Strategy<T> Nested<T>(Func<Strategy<T>> strategy, Func<Strategy<T>> end)
    {
        return new NestedStrategy<T>(strategy, end);
    }

    /// <summary>A strategy that is looked up when it generates its first value, because it needs the one that asks for it. Called by source-generated providers.</summary>
    /// <param name="strategy">Gives the strategy.</param>
    public static Strategy<T> Later<T>(Func<Strategy<T>> strategy)
    {
        return new LazyStrategy<T>(strategy);
    }

    /// <summary>The strategy for a member with a nullable reference type. Called by source-generated providers.</summary>
    /// <param name="strategy">Generates the values that aren't <see langword="null"/>.</param>
    public static Strategy<T?> OrNull<T>(Strategy<T> strategy)
        where T : class
    {
        return new NullableReferenceStrategy<T>(strategy);
    }

    /// <summary>
    /// Remembers which values the constructor or a property of <paramref name="type"/> refused, so that the failure message can show them.
    /// Called by source-generated providers.
    /// </summary>
    /// <param name="failure">What it threw.</param>
    /// <param name="type">The type that couldn't be made.</param>
    /// <param name="arguments">The arguments of the constructor.</param>
    /// <param name="properties">The values of the properties.</param>
    public static void Refused(Exception failure, Type type, (string Name, object? Value)[] arguments, (string Name, object? Value)[] properties)
    {
        FailedValue.Add(failure, () => RefusedValues.Format(type, arguments, properties));
    }

    /// <summary>Gets the context that generated partial constructors draw their values from.</summary>
    /// <exception cref="InvalidOperationException">Thrown when no scope is active.</exception>
    public static IGenerationContext CurrentContext =>
        Context.Value
            ?? throw new InvalidOperationException(
                "No IGenerationContext is active. Partial constructors may only be called inside a Conjecture test.");

    /// <summary>Makes <paramref name="context"/> the current context until the returned scope is disposed.</summary>
    public static IDisposable UseContext(IGenerationContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        var previous = Context.Value;
        Context.Value = context;
        return new Scope(previous);
    }

    /// <summary>The strategy that the source generator registered for a parameter of <paramref name="type"/>, if any.</summary>
    internal static IGeneratableStrategy? FindParameterStrategy(Type type)
    {
        return parameterResolver?.Invoke(type) as IGeneratableStrategy;
    }

    /// <summary>The registered provider factory for <paramref name="type"/>, if any.</summary>
    internal static Func<IStrategyProvider>? FindProvider(Type type)
    {
        return Providers.GetValueOrDefault(type);
    }

    /// <summary>
    /// The strategy from the provider with <c>[DefaultStrategy]</c>, if any. There is none while that provider makes its strategy, so
    /// that it can use the generated one.
    /// </summary>
    internal static IStrategyProvider? FindDefaultProvider(Type type)
    {
        return !IsCreatingDefault(type) && DefaultProviders.TryGetValue(type, out var factory) ? factory() : null;
    }

    /// <summary>What to do when nothing was generated for <paramref name="type"/>, which happens when only generic code names it.</summary>
    internal static string HowToGenerate(Type type)
    {
        return $"Add [assembly: GenerateStrategy<{TypeName.Of(type)}>] to the test project, or write an IStrategyProvider<T> with [DefaultStrategy].";
    }

    /// <summary>Whether a provider with <c>[DefaultStrategy]</c> is making its strategy, so that other strategies found now can differ from later ones.</summary>
    internal static bool IsCreatingDefaults => defaultsInCreation is { Count: > 0 };

    internal static Strategy<T> CreateDefault<T>(IStrategyProvider provider)
    {
        if (!RuntimeHelpers.TryEnsureSufficientExecutionStack())
        {
            throw new ConjectureException(
                $"{TypeName.Of(provider.GetType())} calls Strategy.For<{TypeName.Of(typeof(T))}>() while it generates a value, which never ends. Call it before, outside of Strategy.Compose.");
        }

        defaultsInCreation ??= [];
        defaultsInCreation.Add(typeof(T));
        try
        {
            return ((IStrategyProvider<T>)provider).Create();
        }
        finally
        {
            defaultsInCreation.Remove(typeof(T));
        }
    }

    private static bool IsCreatingDefault(Type type)
    {
        return defaultsInCreation?.Contains(type) == true;
    }

    [UnconditionalSuppressMessage("Trimming", "IL2026", Justification = "The caller names T, and a provider is only looked up by reflection when none is registered.")]
    [UnconditionalSuppressMessage("AOT", "IL3050", Justification = "Types with a registered provider don't need dynamic code. The rest fail with a clear exception.")]
    internal static Strategy<T> Resolve<T>()
    {
        if (FindDefaultProvider(typeof(T)) is { } provider)
        {
            return CreateDefault<T>(provider);
        }

        if (Providers.TryGetValue(typeof(T), out var factory))
        {
            return ((IStrategyProvider<T>)factory()).Create();
        }

        try
        {
            return TypeStrategies.For<T>();
        }
        catch (NotSupportedException ex)
        {
            throw new InvalidOperationException(
                $"Strategy.For<{TypeName.Of(typeof(T))}>() found no strategy. {ex.Message}", ex);
        }
    }

    /// <summary>Resolves an override-aware strategy for <typeparamref name="T"/> using the registered <see cref="IStrategyProvider"/> and the provided <paramref name="cfg"/>. Throws if the type is not registered.</summary>
    internal static Strategy<T> ResolveWithOverrides<T>(ForConfiguration<T> cfg)
    {
        var key = typeof(T);
        return !OverrideProviders.TryGetValue(key, out var factory)
            ? throw new ConjectureException(
                $"No strategy was generated for {TypeName.Of(key)}, so nothing can be overridden. {HowToReplaceOverride<T>()}")
            : (Strategy<T>)factory(cfg);
    }

    /// <summary>What to do instead of an override. The generator writes nothing for some types, and then the advice to ask for it leads nowhere.</summary>
    private static string HowToReplaceOverride<T>()
    {
        var name = TypeName.Of(typeof(T));
        if (typeof(T).IsInterface || typeof(T).IsAbstract)
        {
            return $"It is {(typeof(T).IsInterface ? "an interface" : "abstract")}, so override the properties of the types that implement it, and combine those strategies with Strategy.OneOf.";
        }

        try
        {
            _ = Resolve<T>();
            return $"Its values aren't made from its properties. Change them with Select, as in Strategy.For<{name}>().Select(...), or write them with Strategy.Compose.";
        }
        catch (Exception ex) when (ex is InvalidOperationException or ConjectureException)
        {
            return HowToGenerate(typeof(T));
        }
    }

    [UnconditionalSuppressMessage("Trimming", "IL2026", Justification = "Only clears a cache.")]
    [UnconditionalSuppressMessage("AOT", "IL3050", Justification = "Only clears a cache.")]
    private static void ResetStrategies()
    {
        TypeStrategies.Reset();
    }

    private sealed class Scope(IGenerationContext? previous) : IDisposable
    {
        public void Dispose()
        {
            Context.Value = previous;
        }
    }
}