// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

namespace Conjecture;

/// <summary>A <see cref="Strategy{T}"/> with a fixed seed, so that sampling gives the same values each time. Made by <c>WithSeed</c>.</summary>
/// <typeparam name="T">The type of value produced by the underlying strategy.</typeparam>
public readonly record struct SeededStrategy<T>
{
    internal SeededStrategy(Strategy<T> strategy, ulong seed)
    {
        Strategy = strategy;
        Seed = seed;
    }

    /// <summary>The underlying strategy.</summary>
    public Strategy<T> Strategy { get; }

    /// <summary>The seed used for sampling.</summary>
    public ulong Seed { get; }
}
