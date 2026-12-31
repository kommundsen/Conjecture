// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

namespace Conjecture.Internal;

internal static class Amount
{
    /// <summary>Writes a number with its noun, such as <c>1 example</c> or <c>2 examples</c>.</summary>
    internal static string Of(long count, string noun)
    {
        return $"{count} {noun}{(count == 1 ? "" : "s")}";
    }
}