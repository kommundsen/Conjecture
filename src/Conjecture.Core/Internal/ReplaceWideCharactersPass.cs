// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

namespace Conjecture.Internal;

/// <summary>
/// Replaces a character above U+FFFF with one or two that take one char each, everywhere in a string at once. When a bug
/// needs a character that repeats, <see cref="SplitWideCharactersPass"/> can't do that, because it tries only the simplest
/// character and that one can already have another role.
/// </summary>
internal sealed class ReplaceWideCharactersPass : IShrinkPass
{
    // White space, a symbol, a digit, and letters, with the first one after ASCII last. Other passes make it simpler from there.
    private static readonly ulong[] Replacements = [' ', '!', '0', 'A', 'a', '~' + 1];

    public string PassName => "replace_wide_characters";

    public async ValueTask<bool> TryReduce(ShrinkState state)
    {
        var progress = false;
        HashSet<ulong> done = [];
        while (SplitWideCharactersPass.FindWide(state.Nodes).Find(i => !done.Contains(state.Nodes[i].Value)) is var first && first > 0)
        {
            var wide = state.Nodes[first];
            done.Add(wide.Value);
            progress |= await TryReplace(state, wide);
        }

        return progress;
    }

    private static async ValueTask<bool> TryReplace(ShrinkState state, IRNode wide)
    {
        for (var count = 1; count <= 2; count++)
        {
            foreach (var replacement in Replacements.Prepend(wide.Min).Distinct())
            {
                if (replacement >= wide.Min && replacement < wide.Value && await state.TryUpdate(Replace(state.Nodes, wide.Value, replacement, count)))
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static List<IRNode> Replace(IReadOnlyList<IRNode> nodes, ulong wide, ulong replacement, int count)
    {
        HashSet<int> replaced = [.. SplitWideCharactersPass.FindWide(nodes).Where(i => nodes[i].Value == wide)];
        List<IRNode> candidate = [];
        var length = 0;
        for (var i = 0; i < nodes.Count; i++)
        {
            if (nodes[i].Kind == IRNodeKind.StringLength)
            {
                length = candidate.Count;
            }

            if (!replaced.Contains(i))
            {
                candidate.Add(nodes[i]);
                continue;
            }

            candidate.AddRange(Enumerable.Repeat(nodes[i].WithValue(replacement), count));
            candidate[length] = candidate[length].WithValue(candidate[length].Value - (ulong)(2 - count));
        }

        return candidate;
    }
}
