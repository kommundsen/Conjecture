// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

// Derived from the Python Hypothesis library.
// Original copyright: Copyright (c) 2013-present, David R. MacIver and contributors.

namespace Conjecture.Internal;

/// <summary>
/// Lowers numbers in steps of other sizes than <see cref="IntegerReductionPass"/>, for bugs that only some numbers have,
/// such as even ones or multiples of 3.
/// </summary>
internal sealed class LexMinimizePass : IShrinkPass
{
    private const ulong LargestSmallStep = 20;

    // The even ones first, because they keep the sign.
    private static readonly ulong[] Steps =
    [
        .. Enumerable.Range(1, (int)LargestSmallStep / 2).Select(i => (ulong)i * 2),
        .. Enumerable.Range(0, (int)LargestSmallStep / 2).Select(i => ((ulong)i * 2) + 1),
        .. Enumerable.Range(5, 59).Select(i => 1UL << i),
    ];

    public string PassName => "lex_minimize";

    public async ValueTask<bool> TryReduce(ShrinkState state)
    {
        var progress = false;
        StuckNodes stuck = new();
        for (var i = 0; i < state.Nodes.Count; i++)
        {
            var node = state.Nodes[i];
            if (!node.IsIntegerLike || stuck.IsStuck(state, node))
            {
                continue;
            }

            var isLowered = false;
            foreach (var step in Steps)
            {
                if (await ShrinkHelper.Lower(state, [i], step))
                {
                    isLowered = true;
                    break;
                }
            }

            stuck.Note(node, isLowered);
            progress |= isLowered;
        }

        return progress;
    }
}