// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

namespace Conjecture;

/// <summary>Constrains generated strings to match <paramref name="pattern"/>.</summary>
[AttributeUsage(AttributeTargets.Parameter | AttributeTargets.Property, AllowMultiple = false)]
public sealed class StrategyRegexAttribute(string pattern) : Attribute
{
    /// <summary>Gets the regex pattern generated strings must match.</summary>
    public string Pattern { get; } = pattern;

    /// <summary>Gets or sets whether escapes such as <c>\d</c>, and characters that the pattern doesn't name, are ASCII or from all of Unicode.</summary>
    public UnicodeCoverage UnicodeCoverage { get; set; } = UnicodeCoverage.Ascii;
}