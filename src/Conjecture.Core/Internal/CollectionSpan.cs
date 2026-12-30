// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

namespace Conjecture.Internal;

/// <summary>
/// Where a collection is among the nodes: the node with its size, and the node that each element starts at.
/// The last start is where the last element ends.
/// </summary>
/// <param name="SizeNode">The node with the size.</param>
/// <param name="Starts">The node that each element starts at.</param>
/// <param name="FirstValuesAlone">
/// What the first number of each element should be when other elements are gone, or <see langword="null"/> if it stays the same.
/// </param>
internal sealed record CollectionSpan(int SizeNode, int[] Starts, ulong[]? FirstValuesAlone = null)
{
    internal int Count => Starts.Length - 1;

    internal int End => Starts[^1];
}