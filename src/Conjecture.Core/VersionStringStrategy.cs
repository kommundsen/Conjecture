// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using Conjecture.Core.Internal;

namespace Conjecture.Core;

internal sealed class VersionStringStrategy(int maxMajor, int maxMinor, int maxPatch) : Strategy<string>
{
    internal override string Generate(ConjectureData data)
    {
        var major = DrawComponent(data, maxMajor);
        var minor = DrawComponent(data, maxMinor);
        var patch = DrawComponent(data, maxPatch);
        return $"{major}.{minor}.{patch}";
    }

    private static string DrawComponent(ConjectureData data, int max)
    {
        // Fixed-length single-digit generation so NumericAwareShrinkPass sees StringChar nodes
        // and can shrink each component toward '0' independently.
        data.NextStringLength(1UL, 1UL);
        var digit = (char)data.NextStringChar('0', (ulong)('0' + max));
        return digit.ToString();
    }
}