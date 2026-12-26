// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

namespace Conjecture.Internal;

/// <summary>
/// Where a collection is among the nodes: the node with its size, and the node that each element starts at.
/// The last start is where the last element ends.
/// </summary>
internal sealed record CollectionSpan(int SizeNode, int[] Starts)
{
    internal int Count => Starts.Length - 1;

    internal int End => Starts[^1];
}