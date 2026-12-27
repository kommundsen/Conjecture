// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

namespace Conjecture;

/// <summary>How fast the time of a method may grow with its input, for <c>Property.ForAllSizes</c>.</summary>
public enum Growth
{
    /// <summary>Twice as many items take about twice as long. Sorting (n log n) is fine too, because the difference is too small to measure.</summary>
    Linear = 0,

    /// <summary>Twice as many items take about four times as long, as with a loop inside a loop.</summary>
    Quadratic = 1,
}