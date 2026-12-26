// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

// Derived from the Python Hypothesis library.
// Original copyright: Copyright (c) 2013-present, David R. MacIver and contributors.

using Conjecture.Internal;

namespace Conjecture;

internal sealed class SetStrategy<T>(Strategy<T> inner, int minSize, int maxSize) : Strategy<IReadOnlySet<T>>
{
    private const int MaxAttemptsPerElement = 200;

    internal override IReadOnlySet<T> Generate(ConjectureData data)
    {
        var size = CollectionElements.DrawSize(data, minSize, maxSize);
        var set = new HashSet<T>(size);
        var starts = data.StartCollection(size);
        for (var i = 0; i < size; i++)
        {
            int attempt;
            for (attempt = 0; attempt < MaxAttemptsPerElement; attempt++)
            {
                if (set.Add(inner.Generate(data)))
                {
                    break;
                }
            }
            if (attempt == MaxAttemptsPerElement)
            {
                if (set.Count >= minSize)
                {
                    break;
                }

                data.MarkInvalid();
                throw new UnsatisfiedAssumptionException("Couldn't find enough distinct values for the set.");
            }

            data.EndElement(starts, i);
        }

        data.EndCollection(starts, set.Count);
        return set;
    }
}