// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

namespace Conjecture;

/// <summary>
/// Limits the number of items in an array, list, set or dictionary to [<paramref name="minSize"/>, <paramref name="maxSize"/>].
/// Without it, a collection has 0 to 100 items.
/// </summary>
/// <example><code>[StrategySize(1, 10)] List&lt;int&gt; numbers</code></example>
[AttributeUsage(AttributeTargets.Parameter | AttributeTargets.Property, AllowMultiple = false)]
public sealed class StrategySizeAttribute(int minSize, int maxSize) : Attribute
{
    /// <summary>Gets the lowest number of items.</summary>
    public int MinSize { get; } = minSize;

    /// <summary>Gets the highest number of items.</summary>
    public int MaxSize { get; } = maxSize;
}