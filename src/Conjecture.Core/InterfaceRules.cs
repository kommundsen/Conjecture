// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

namespace Conjecture;

/// <summary>The rules that <c>Property.ForAllInterfaceRules</c> checks. Name one there to leave it out.</summary>
[Flags]
public enum InterfaceRules
{
    /// <summary>No rule, so none is left out.</summary>
    None = 0,

    /// <summary>
    /// A value equals itself, but not <see langword="null"/> or an object of another type. <c>a.Equals(b)</c> and <c>b.Equals(a)</c> give the
    /// same answer, and so do <c>Equals(T)</c> and <c>Equals(object)</c>.
    /// </summary>
    Equality = 1,

    /// <summary>Equal values have equal hash codes. Otherwise, a dictionary or set doesn't find them.</summary>
    HashCodes = 2,

    /// <summary><c>==</c> and <c>!=</c> agree with <c>Equals</c>, and work with <see langword="null"/>.</summary>
    EqualityOperators = 4,

    /// <summary><c>CompareTo</c> puts all values in one order, with <see langword="null"/> first. Sorting depends on it.</summary>
    Order = 8,

    /// <summary><c>CompareTo</c> returns 0 only for equal values. Leave it out for a type that sorts by a part of its value.</summary>
    OrderMatchesEquality = 16,

    /// <summary><c>&lt;</c>, <c>&gt;</c>, <c>&lt;=</c> and <c>&gt;=</c> agree with <c>CompareTo</c>.</summary>
    OrderOperators = 32,

    /// <summary>
    /// <c>TryParse</c> never throws, and accepts the same texts as <c>Parse</c>, with the same result. The versions for strings, spans and
    /// UTF-8 agree.
    /// </summary>
    Parsing = 64,

    /// <summary><c>Parse</c> can read what <c>ToString</c> writes, and the value that it returns gives the same text.</summary>
    TextRoundTrip = 128,

    /// <summary><c>TryFormat</c> writes the same as <c>ToString</c>, and returns <see langword="false"/> if there is too little room.</summary>
    Formatting = 256,
}
