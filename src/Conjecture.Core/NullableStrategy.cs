// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

// Derived from the Python Hypothesis library.
// Original copyright: Copyright (c) 2013-present, David R. MacIver and contributors.

using Conjecture.Internal;

namespace Conjecture;

internal sealed class NullableStrategy<T>(Strategy<T> inner) : Strategy<T?> where T : struct
{
    internal override T? Generate(ConjectureData data)
    {
        var isNull = data.NextInteger(0, 9) == 0;
        return isNull ? null : inner.Generate(data);
    }
}

internal sealed class NullableReferenceStrategy<T>(Strategy<T> inner) : Strategy<T?> where T : class
{
    internal override T? Generate(ConjectureData data)
    {
        var isNull = data.NextInteger(0, 9) == 0;
        return isNull ? null : inner.Generate(data);
    }
}
