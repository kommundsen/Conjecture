// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

namespace Conjecture;

/// <summary>Which characters to use where a pattern allows many, such as <c>.</c>, <c>[^a]</c>, <c>\d</c>, <c>\W</c> and <c>\p{L}</c>. Characters that the pattern names are always used.</summary>
public enum UnicodeCoverage
{
    /// <summary>Printable ASCII, unless only other characters match.</summary>
    Ascii = 0,

    /// <summary>All characters up to U+FFFF, so not an emoji such as U+1F600. Half of the strings are still ASCII, and none has half of a surrogate pair.</summary>
    Full = 1,
}