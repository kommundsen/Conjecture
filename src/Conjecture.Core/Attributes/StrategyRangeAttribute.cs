// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

namespace Conjecture;

/// <summary>
/// Limits the values of a member or test parameter to a range that includes both limits. It can be a number of any type, or a
/// <see cref="DateOnly"/>, <see cref="DateTime"/>, <see cref="DateTimeOffset"/>, <see cref="TimeOnly"/> or <see cref="TimeSpan"/>.
/// </summary>
/// <example><code>[StrategyRange(1, 100)] int count, [StrategyRange("2026-01-01", "2026-12-31")] DateOnly day</code></example>
[AttributeUsage(AttributeTargets.Parameter | AttributeTargets.Property, AllowMultiple = false)]
public sealed class StrategyRangeAttribute : Attribute
{
    /// <summary>Limits the values to [<paramref name="min"/>, <paramref name="max"/>].</summary>
    public StrategyRangeAttribute(long min, long max)
    {
        Min = min;
        Max = max;
    }

    /// <summary>Limits the values to [<paramref name="min"/>, <paramref name="max"/>].</summary>
    public StrategyRangeAttribute(ulong min, ulong max)
    {
        Min = min;
        Max = max;
    }

    /// <summary>Limits the values to [<paramref name="min"/>, <paramref name="max"/>].</summary>
    public StrategyRangeAttribute(double min, double max)
    {
        Min = min;
        Max = max;
    }

    /// <summary>
    /// Limits the values to [<paramref name="min"/>, <paramref name="max"/>], for a type that an attribute can't hold. Dates and
    /// times are written like <c>2026-12-31</c>, <c>23:59</c> and <c>2026-12-31T23:59:59Z</c>, and numbers like <c>0.1</c>,
    /// whatever the culture is.
    /// </summary>
    public StrategyRangeAttribute(string min, string max)
    {
        Min = min;
        Max = max;
    }

    /// <summary>Gets the inclusive lower bound, as it was given: a <see cref="long"/>, <see cref="ulong"/>, <see cref="double"/> or <see cref="string"/>.</summary>
    public object Min { get; }

    /// <summary>Gets the inclusive upper bound, as it was given: a <see cref="long"/>, <see cref="ulong"/>, <see cref="double"/> or <see cref="string"/>.</summary>
    public object Max { get; }
}