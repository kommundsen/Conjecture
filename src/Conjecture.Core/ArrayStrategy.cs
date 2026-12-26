// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using Conjecture.Internal;

namespace Conjecture;

internal sealed class ArrayStrategy<T>(Strategy<T> inner, int minSize, int maxSize) : Strategy<T[]>
{
    internal override T[] Generate(ConjectureData data)
    {
        var size = CollectionElements.DrawSize(data, minSize, maxSize);
        return CollectionElements.Generate(data, inner, size);
    }
}