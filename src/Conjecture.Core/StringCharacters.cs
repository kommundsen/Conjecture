// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

namespace Conjecture;

/// <summary>Which characters a generated string can have.</summary>
public enum StringCharacters
{
    /// <summary>
    /// Printable ASCII, and in half of the strings also some letters of other languages, emoji, line breaks and tabs, like
    /// <c>Strategy.Strings()</c>.
    /// </summary>
    Text = 0,

    /// <summary>Like <see cref="Text"/>, without line breaks and tabs.</summary>
    Printable = 1,

    /// <summary>Printable ASCII, from space to <c>~</c>.</summary>
    PrintableAscii = 2,

    /// <summary>Like <see cref="Text"/>, and in some of the strings also other control characters, such as <c>\0</c> and escape.</summary>
    WithControl = 3,
}