// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

namespace Conjecture.Internal;

/// <summary>Where the values of an example are that can contain others of the same kind, such as the terms in a term.</summary>
/// <param name="Values">The values. One that contains another comes before it.</param>
/// <param name="Ends">
/// The nodes before which a strategy would choose whether to go deeper, but was as deep as it goes. In the order of the nodes.
/// </param>
internal sealed record NestedValues(ValueSpan[] Values, int[] Ends)
{
    internal static NestedValues None { get; } = new([], []);
}

/// <summary>Where one value is among the nodes.</summary>
/// <param name="Kind">What made the value. One value can only take the place of another if both have the same kind.</param>
/// <param name="Start">The first node of the value.</param>
/// <param name="End">The node after its last one.</param>
/// <param name="FirstEnd">The index of its first one in <see cref="NestedValues.Ends"/>.</param>
/// <param name="LastEnd">The index after its last one in <see cref="NestedValues.Ends"/>.</param>
/// <param name="Levels">How many levels the value can have, or <see langword="null"/> if no node says so.</param>
internal readonly record struct ValueSpan(object Kind, int Start, int End, int FirstEnd, int LastEnd, int? Levels);

/// <summary>What <see cref="ConjectureData.StartValue"/> gives <see cref="ConjectureData.EndValue"/>.</summary>
internal readonly record struct ValueStart(int Node, int End);