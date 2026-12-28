// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

// Derived from the Python Hypothesis library.
// Original copyright: Copyright (c) 2013-present, David R. MacIver and contributors.

using Conjecture.Internal;

namespace Conjecture;

/// <param name="keyStrategy">Makes the keys.</param>
/// <param name="valueStrategy">Makes the values.</param>
/// <param name="create">Makes an empty dictionary for a number of entries. The dictionary decides which keys are the same.</param>
/// <param name="minSize">The smallest number of entries.</param>
/// <param name="maxSize">The largest number of entries.</param>
internal sealed class DictionaryStrategy<TKey, TValue, TDictionary>(
    Strategy<TKey> keyStrategy, Strategy<TValue> valueStrategy, Func<int, TDictionary> create, int minSize, int maxSize)
    : Strategy<TDictionary>
    where TKey : notnull
    where TDictionary : IDictionary<TKey, TValue>
{
    private const int MaxAttemptsPerElement = 200;

    internal override TDictionary Generate(ConjectureData data)
    {
        var size = CollectionElements.DrawSize(data, minSize, maxSize);
        var dict = create(size);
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