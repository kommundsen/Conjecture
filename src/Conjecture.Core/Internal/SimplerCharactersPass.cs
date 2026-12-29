// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

namespace Conjecture.Internal;

/// <summary>
/// Lowers many characters of a long text at once, to one that is simple but not the simplest. When a bug needs letters,
/// <see cref="ZeroBlocksPass"/> can't change them, and the other passes would lower thousands of them one by one.
/// </summary>
internal sealed class SimplerCharactersPass : IShrinkPass
{
    private const int SmallestShare = 32;

    /// <summary>One of each kind that code treats differently: a symbol, a digit, letters, and the first one after ASCII.</summary>
    private static readonly ulong[] Targets = ['!', '0', 'A', 'a', '~' + 1];

    public string PassName => "simpler_characters";

    public async ValueTask<bool> TryReduce(ShrinkState state)
    {
        var progress = false;
        foreach (var target in Targets)
        {
            var count = state.Nodes.Count;
            if (count <= ShrinkHelper.Large)
            {
                break;
            }

            for (var size = count; size >= count / SmallestShare; size /= 2)
            {
                for (var end = state.Nodes.Count; end > 0; end = Math.Min(end - size, state.Nodes.Count))
                {
                    progress |= await TryLower(state, Math.Max(0, end - size), end, target);
                }
            }
        }

        return progress;
    }

    private static async ValueTask<bool> TryLower(ShrinkState state, int start, int end, ulong target)
    {
        IRNode[]? candidate = null;
        for (var i = start; i < end; i++)
        {
            var node = state.Nodes[i];
            if (node.Kind == IRNodeKind.StringChar && node.Value > target && node.Min < target)
            {
                candidate ??= [.. state.Nodes];
                candidate[i] = node.WithValue(target);
            }
        }

        return candidate is not null && await state.TryUpdate(candidate);
    }
}
