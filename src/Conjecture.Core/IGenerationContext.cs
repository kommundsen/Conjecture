// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

// Derived from the Python Hypothesis library.
// Original copyright: Copyright (c) 2013-present, David R. MacIver and contributors.

namespace Conjecture;

/// <summary>Provides imperative generation and assumption operations within a <c>Strategy.Compose</c> body.</summary>
public interface IGenerationContext
{
    /// <summary>Generates a value from <paramref name="strategy"/>.</summary>
    T Generate<T>(Strategy<T> strategy);

    /// <summary>Rejects the current example if <paramref name="condition"/> is false.</summary>
    void Assume(bool condition);

    /// <summary>Records a number that later examples try to make larger.</summary>
    /// <param name="observation">The value to maximize. Must be finite (not NaN or Infinity).</param>
    /// <param name="label">Tells several observations in one test apart. Each label is maximized on its own.</param>
    void Maximize(double observation, string label = "default");

    /// <summary>Records a number that later examples try to make smaller.</summary>
    /// <param name="observation">The value to minimize. Must be finite (not NaN or Infinity).</param>
    /// <param name="label">Tells several observations in one test apart. Each label is minimized on its own.</param>
    void Minimize(double observation, string label = "default");
}