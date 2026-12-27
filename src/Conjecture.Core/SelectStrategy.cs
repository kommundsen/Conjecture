// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

// Derived from the Python Hypothesis library.
// Original copyright: Copyright (c) 2013-present, David R. MacIver and contributors.

using Conjecture.Internal;

namespace Conjecture;

internal sealed class SelectStrategy<TSource, TResult>(Strategy<TSource> source, Func<TSource, TResult> selector) : Strategy<TResult>
{
    internal override TResult Generate(ConjectureData data)
    {
        return data.Experiment is null ? selector(source.Generate(data)) : data.DrawObject(() => selector(data.DrawPart(source)));
    }
}