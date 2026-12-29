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
    /// <exception cref="ConjectureException">Thrown when <paramref name="selector"/> isn't a property of the type, or is one that already has an override.</exception>
    public ForConfiguration<T> Override<TProperty, TValue>(Expression<Func<T, TProperty>> selector, Strategy<TValue> strategy)
        where TValue : TProperty
    {
        ArgumentNullException.ThrowIfNull(selector);
        ArgumentNullException.ThrowIfNull(strategy);

        if (selector.Body is not MemberExpression { Expression: ParameterExpression } property)
        {
            throw new ConjectureException($"Override for {Internal.TypeName.Of(typeof(T))} needs one property of the type, such as x => x.Name, and not {selector.Parameters[0].Name} => {TextOf(selector.Body)}.{HintFor(selector.Body)}");
        }

        if (!overrides.TryAdd(property.Member.Name, strategy as Strategy<TProperty> ?? strategy.Select(static value => (TProperty)value)))
        {
            throw new ConjectureException($"{Internal.TypeName.Of(typeof(T))}.{property.Member.Name} is overridden twice. Keep one of them.");
        }

        return this;
    }

    /// <summary>How to override a property of a property.</summary>
    private static string HintFor(Expression selected)
    {
        return selected is UnaryExpression { NodeType: ExpressionType.Convert, Operand: MemberExpression { Expression: ParameterExpression } property }
            ? $" Leave out the cast, as in x => x.{property.Member.Name}."
            : selected is MemberExpression { Expression: MemberExpression { Expression: ParameterExpression } outer } inner
            ? $" Override {outer.Member.Name} instead, with Strategy.For<{Internal.TypeName.Of(outer.Type)}>(c => c.Override(x => x.{inner.Member.Name}, ...))."
            : "";
    }

    /// <summary>Writes the selector as in the code. .NET shows a cast as a method, and a variable as the class that the compiler made for it.</summary>
    private static string TextOf(Expression selected)
    {
        return selected switch
        {
            MemberExpression { Expression: ConstantExpression or null } variable => variable.Member.Name,
            MemberExpression { Expression: { } owner } member => $"{(owner is UnaryExpression ? $"({TextOf(owner)})" : TextOf(owner))}.{member.Member.Name}",
            UnaryExpression { NodeType: ExpressionType.Convert } cast => $"({Internal.TypeName.Of(cast.Type)}){TextOf(cast.Operand)}",
            _ => selected.ToString(),
        };
    }

    /// <summary>Infrastructure — called by source-generated providers. Refuses an override that would have no effect.</summary>
    /// <param name="names">The properties that are generated.</param>
    /// <exception cref="ConjectureException">Thrown when another property is overridden. A strategy can be made while an example runs, and any other exception would count as a failing example.</exception>
    [EditorBrowsable(EditorBrowsableState.Never)]
    public void AllowOnly(params string[] names)
    {
        ArgumentNullException.ThrowIfNull(names);
        foreach (var name in overrides.Keys)
        {
            if (!names.Contains(name, StringComparer.Ordinal))
            {
                throw new ConjectureException(
                    $"{Internal.TypeName.Of(typeof(T))}.{name} can't be overridden, because no parameter of the constructor has its name, and it can't be set. What can be: {string.Join(", ", names)}.");
            }
        }
    }

    /// <summary>Infrastructure — called by source-generated <c>CreateWithOverrides</c> methods. Returns the override strategy for <paramref name="propertyName"/>, or <see langword="null"/> if not overridden.</summary>
    [EditorBrowsable(EditorBrowsableState.Never)]
    public Strategy<TProp>? TryGet<TProp>(string propertyName)
    {
        return overrides.TryGetValue(propertyName, out var value) ? (Strategy<TProp>)value : null;
    }
}