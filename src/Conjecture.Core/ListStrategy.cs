// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

// Derived from the Python Hypothesis library.
// Original copyright: Copyright (c) 2013-present, David R. MacIver and contributors.

using Conjecture.Internal;

namespace Conjecture;

internal sealed class ListStrategy<T>(Strategy<T> inner, int minSize, int maxSize) : Strategy<List<T>>
{
    internal override List<T> Generate(ConjectureData data)
    {
        var size = CollectionElements.DrawSize(data, minSize, maxSize);
        return [.. CollectionElements.Generate(data, inner, size)];
    }
}