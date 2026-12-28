// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics.CodeAnalysis;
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

    private static readonly AsyncLocal<IGenerationContext?> Context = new();

    private static Func<Type, object?>? parameterResolver;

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

    [UnconditionalSuppressMessage("Trimming", "IL2026", Justification = "The caller names T, and a provider is only looked up by reflection when none is registered.")]
    [UnconditionalSuppressMessage("AOT", "IL3050", Justification = "Types with a registered provider don't need dynamic code. The rest fail with a clear exception.")]
    internal static Strategy<T> Resolve<T>()
    {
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
                $"No IStrategyProvider<T> is registered for '{typeof(T)}'. {ex.Message}", ex);
        }
    }

    /// <summary>Resolves an override-aware strategy for <typeparamref name="T"/> using the registered <see cref="IStrategyProvider"/> and the provided <paramref name="cfg"/>. Throws if the type is not registered.</summary>
    internal static Strategy<T> ResolveWithOverrides<T>(ForConfiguration<T> cfg)
    {
        var key = typeof(T);
        return !OverrideProviders.TryGetValue(key, out var factory)
            ? throw new InvalidOperationException(
                $"No IStrategyProvider<T> is registered for '{key.FullName}'. Decorate the type with [GenerateStrategy].")
            : (Strategy<T>)factory(cfg);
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