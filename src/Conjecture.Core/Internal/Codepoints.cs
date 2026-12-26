// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

namespace Conjecture.Internal;

/// <summary>Numbers the codepoints without the surrogates. Below the surrogates the number is the codepoint.</summary>
internal static class Codepoints
{
    private const int FirstSurrogate = 0xD800;
    private const int LastSurrogate = 0xDFFF;
    private const int SurrogateCount = LastSurrogate - FirstSurrogate + 1;

    /// <summary>The number of <paramref name="codepoint"/>. A surrogate gets the number of the first character after it.</summary>
    internal static ulong ToNumber(int codepoint)
    {
        return codepoint switch
        {
            < FirstSurrogate => (ulong)codepoint,
            <= LastSurrogate => FirstSurrogate,
            _ => (ulong)(codepoint - SurrogateCount),
        };
    }

    internal static int FromNumber(ulong number)
    {
        var codepoint = (int)number;
        return codepoint < FirstSurrogate ? codepoint : codepoint + SurrogateCount;
    }
}