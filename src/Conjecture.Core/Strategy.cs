// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

// Derived from the Python Hypothesis library.
// Original copyright: Copyright (c) 2013-present, David R. MacIver and contributors.

using Conjecture.Internal;

namespace Conjecture;

/// <summary>Base class for all Conjecture strategies that generate values of type <typeparamref name="T"/>.</summary>
/// <typeparam name="T">The type of value produced by this strategy.</typeparam>
public abstract class Strategy<T> : IGeneratableStrategy
{
    // Only Conjecture's own packages can derive from this. Users build strategies with Strategy.Compose or LINQ.
    private protected Strategy(string? label = null)
    {
        Label = label;
    }

    /// <summary>Label used in counterexample output, or null if unlabeled.</summary>
    public string? Label { get; }

    /// <summary>The smallest and largest value there can be, or <see langword="null"/> if this strategy doesn't know.</summary>
    internal virtual (T Min, T Max)? Limits => null;

    internal abstract T Generate(ConjectureData data);

    object? IGeneratableStrategy.GenerateBoxed(ConjectureData data)
    {
        return Generate(data);
    }
}