// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

namespace Conjecture.Interactive;

/// <summary>A single step in a shrink trace.</summary>
public readonly record struct ShrinkStep<T>
{
    // Internal, and without a Deconstruct method, so that a step can get more properties later.
    internal ShrinkStep(T value)
    {
        Value = value;
    }

    /// <summary>The value that still fails after this step.</summary>
    public T Value { get; }
}
