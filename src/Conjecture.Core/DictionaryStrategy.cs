// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

// Derived from the Python Hypothesis library.
// Original copyright: Copyright (c) 2013-present, David R. MacIver and contributors.

using Conjecture.Internal;

namespace Conjecture;

internal sealed class DictionaryStrategy<TKey, TValue>(
    Strategy<TKey> keyStrategy, Strategy<TValue> valueStrategy, int minSize, int maxSize)
    : Strategy<IReadOnlyDictionary<TKey, TValue>>
    where TKey : notnull
{
    private const int MaxAttemptsPerElement = 200;

    internal override IReadOnlyDictionary<TKey, TValue> Generate(ConjectureData data)
    {
        var size = CollectionElements.DrawSize(data, minSize, maxSize);
        var dict = new Dictionary<TKey, TValue>(size);
        var starts = data.StartCollection(size);
        for (var i = 0; i < size; i++)
        {
            int attempt;
            for (attempt = 0; attempt < MaxAttemptsPerElement; attempt++)
            {
                var key = keyStrategy.Generate(data);
                if (!dict.ContainsKey(key))
                {
                    dict[key] = valueStrategy.Generate(data);
                    break;
                }
            }
            if (attempt == MaxAttemptsPerElement)
            {
                if (dict.Count >= minSize)
                {
                    break;
                }

                data.MarkInvalid();
                throw new UnsatisfiedAssumptionException("Couldn't find enough distinct keys for the dictionary.");
            }

            data.EndElement(starts, i);
        }

        data.EndCollection(starts, dict.Count);
        return dict;
    }
}