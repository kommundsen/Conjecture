// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq.Expressions;

namespace Conjecture;

/// <summary>Configures property overrides for <see cref="Strategy.For{T}(System.Action{ForConfiguration{T}})"/>.</summary>
public sealed class ForConfiguration<T>
{
    private readonly Dictionary<string, object> overrides = [];

    internal ForConfiguration()
    {
    }

    /// <summary>Overrides the strategy for the property selected by <paramref name="selector"/>.</summary>
    /// <typeparam name="TProperty">The type of the property.</typeparam>
    /// <typeparam name="TValue">The type of the values, such as <c>List&lt;int&gt;</c> for a property of type <c>IReadOnlyList&lt;int&gt;</c>.</typeparam>
    /// <param name="selector">Names one property of the type, such as <c>x => x.Name</c>.</param>
    /// <param name="strategy">The strategy for its values.</param>
    /// <exception cref="ArgumentException">Thrown when <paramref name="selector"/> isn't a property of the type.</exception>
    public ForConfiguration<T> Override<TProperty, TValue>(Expression<Func<T, TProperty>> selector, Strategy<TValue> strategy)
        where TValue : TProperty
    {
        ArgumentNullException.ThrowIfNull(selector);
        ArgumentNullException.ThrowIfNull(strategy);

        if (selector.Body is not MemberExpression { Expression: ParameterExpression } property)
        {
            throw new ArgumentException($"Name one property of the type, such as x => x.Name, and not {selector}.", nameof(selector));
        }

        overrides[property.Member.Name] = strategy as Strategy<TProperty> ?? strategy.Select(static value => (TProperty)value);
        return this;
    }

    /// <summary>Infrastructure — called by source-generated <c>CreateWithOverrides</c> methods. Returns the override strategy for <paramref name="propertyName"/>, or <see langword="null"/> if not overridden.</summary>
    [EditorBrowsable(EditorBrowsableState.Never)]
    public Strategy<TProp>? TryGet<TProp>(string propertyName)
    {
        return overrides.TryGetValue(propertyName, out var value) ? (Strategy<TProp>)value : null;
    }
}