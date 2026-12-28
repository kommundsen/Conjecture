// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using Conjecture.Internal;

namespace Conjecture;

/// <summary>Chooses what an item belongs to. Often it is what an earlier item belongs to, because bugs need several items for one parent.</summary>
internal sealed class LinkStrategy<T>(IReadOnlyList<T> parents) : Strategy<T>
{
    internal override T Generate(ConjectureData data)
    {
        var last = (ulong)(parents.Count - 1);
        ulong? chosen = data.ChooseEarlier(IRNodeKind.Integer, 0, last) is { } earlier ? data.IRNodes[earlier].Value : null;
        return parents[(int)data.NextInteger(0, last, chosen)];
    }
}

/// <summary>Chooses a value, or <see langword="null"/> when there is none.</summary>
internal sealed class ElementOfOrNullStrategy<T>(IReadOnlyList<T> values) : Strategy<T?> where T : class
{
    internal override T? Generate(ConjectureData data)
    {
        return OptionalIndex.Draw(data, values.Count) is { } index ? values[index] : null;
    }
}

/// <summary>Chooses a value of a value type, or <see langword="null"/> when there is none.</summary>
internal sealed class ElementOfOrNullValueStrategy<T>(IReadOnlyList<T> values) : Strategy<T?> where T : struct
{
    internal override T? Generate(ConjectureData data)
    {
        return OptionalIndex.Draw(data, values.Count) is { } index ? values[index] : null;
    }
}

internal static class OptionalIndex
{
    internal static int? Draw(ConjectureData data, int count)
    {
        // Drawn also without values, so that the other values of an item stay the same when shrinking removes the items before it.
        var isNull = data.NextInteger(0, 9) == 0;
        return isNull || count == 0 ? null : (int)data.NextInteger(0, (ulong)(count - 1));
    }
}
