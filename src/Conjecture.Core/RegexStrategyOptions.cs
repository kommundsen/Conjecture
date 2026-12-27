// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

namespace Conjecture;

/// <summary>Options controlling how <c>Strategy.Matching</c> generates strings.</summary>
public sealed class RegexStrategyOptions
{
    /// <summary>Gets whether escapes such as <c>\d</c>, and characters that the pattern doesn't name, are ASCII or from all of Unicode.</summary>
    public UnicodeCoverage UnicodeCoverage { get; init; } = UnicodeCoverage.Ascii;
}