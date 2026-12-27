// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

namespace Conjecture;

/// <summary>Which characters a generated string can have.</summary>
public enum StringCharacters
{
    /// <summary>Printable ASCII, and in half of the strings also some letters of other languages and emoji, like <c>Strategy.Strings()</c>.</summary>
    Printable = 0,

    /// <summary>Printable ASCII, from space to <c>~</c>.</summary>
    PrintableAscii = 1,

    /// <summary>Like <see cref="Printable"/>, and in some of the strings also control characters, such as <c>\0</c>, tabs and line breaks.</summary>
    WithControl = 2,
}