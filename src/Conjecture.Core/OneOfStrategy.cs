// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

// Derived from the Python Hypothesis library.
// Original copyright: Copyright (c) 2013-present, David R. MacIver and contributors.

using Conjecture.Internal;

namespace Conjecture;

internal sealed class OneOfStrategy<T>(Strategy<T>[] strategies) : Strategy<T>
{
    private readonly Strategy<T>[] strategies = strategies.Length > 0
        ? strategies
        : throw new ArgumentException("At least one strategy is required.", nameof(strategies));

    internal override T Generate(ConjectureData data)
    {
        var start = data.StartValue();
        var index = (int)data.NextInteger(0, (ulong)(strategies.Length - 1));
        var value = strategies[index].Generate(data);
        data.EndValue(start, typeof(OneOfStrategy<T>));
        return value;
    }
}