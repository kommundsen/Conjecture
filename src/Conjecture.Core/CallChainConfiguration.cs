// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Diagnostics.CodeAnalysis;
using System.Runtime.CompilerServices;

using Conjecture.Internal;

namespace Conjecture;

/// <summary>The calls that a chain from <see cref="Strategy.CallChains"/> can have.</summary>
/// <remarks>
/// Write the types of the parameters in each lambda, because they decide where the call fits: after each call that returns that type or
/// one that derives from it. Failures shrink towards the calls that were added first.
/// </remarks>
[SuppressMessage("ApiDesign", "RS0026", Justification = "The overloads differ in the number of strategies.")]
public sealed class CallChainConfiguration
{
    private readonly List<ChainCall> calls = [];

    internal CallChainConfiguration()
    {
    }

    internal IReadOnlyList<ChainCall> Calls => calls;

    /// <summary>Adds a call without generated arguments.</summary>
    /// <typeparam name="TInput">What the call is made on.</typeparam>
    /// <typeparam name="TOutput">What it returns.</typeparam>
    /// <param name="call">Makes the call, such as <c>(IQueryable&lt;int&gt; q) => q.Distinct()</c>.</param>
    /// <param name="expression">How failures show the call. The compiler fills in the code of <paramref name="call"/>.</param>
    public CallChainConfiguration Add<TInput, TOutput>(
        Func<TInput, TOutput> call, [CallerArgumentExpression(nameof(call))] string expression = "")
    {
        ArgumentNullException.ThrowIfNull(call);
        return Add<TInput, TOutput>(call, expression, _ => new(input => call((TInput)input!), []));
    }

    /// <summary>Adds a call with one generated argument.</summary>
    /// <typeparam name="TInput">What the call is made on.</typeparam>
    /// <typeparam name="T">The type of the argument.</typeparam>
    /// <typeparam name="TOutput">What the call returns.</typeparam>
    /// <param name="call">Makes the call, such as <c>(IQueryable&lt;int&gt; q, int n) => q.Take(n)</c>.</param>
    /// <param name="argument">The strategy for the argument.</param>
    /// <param name="expression">How failures show the call. The compiler fills in the code of <paramref name="call"/>.</param>
    public CallChainConfiguration Add<TInput, T, TOutput>(
        Func<TInput, T, TOutput> call, Strategy<T> argument, [CallerArgumentExpression(nameof(call))] string expression = "")
    {
        ArgumentNullException.ThrowIfNull(call);
        ArgumentNullException.ThrowIfNull(argument);
        return Add<TInput, TOutput>(call, expression, data =>
        {
            var value = argument.Generate(data);
            return new(input => call((TInput)input!, value), [value]);
        });
    }

    /// <summary>Adds a call with two generated arguments. For more, use a strategy that makes a tuple.</summary>
    /// <typeparam name="TInput">What the call is made on.</typeparam>
    /// <typeparam name="T1">The type of the first argument.</typeparam>
    /// <typeparam name="T2">The type of the second argument.</typeparam>
    /// <typeparam name="TOutput">What the call returns.</typeparam>
    /// <param name="call">Makes the call, such as <c>(string s, char a, char b) => s.Replace(a, b)</c>.</param>
    /// <param name="first">The strategy for the first argument.</param>
    /// <param name="second">The strategy for the second argument.</param>
    /// <param name="expression">How failures show the call. The compiler fills in the code of <paramref name="call"/>.</param>
    public CallChainConfiguration Add<TInput, T1, T2, TOutput>(
        Func<TInput, T1, T2, TOutput> call,
        Strategy<T1> first,
        Strategy<T2> second,
        [CallerArgumentExpression(nameof(call))] string expression = "")
    {
        ArgumentNullException.ThrowIfNull(call);
        ArgumentNullException.ThrowIfNull(first);
        ArgumentNullException.ThrowIfNull(second);
        return Add<TInput, TOutput>(call, expression, data =>
        {
            var value1 = first.Generate(data);
            var value2 = second.Generate(data);
            return new(input => call((TInput)input!, value1, value2), [value1, value2]);
        });
    }

    private CallChainConfiguration Add<TInput, TOutput>(Delegate call, string expression, Func<ConjectureData, BoundCall> bind)
    {
        ArgumentNullException.ThrowIfNull(expression);
        calls.Add(new(typeof(TInput), typeof(TOutput), CallText.Parse(expression, call), bind));
        return this;
    }
}