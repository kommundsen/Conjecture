// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

namespace Conjecture.Internal;

/// <summary>
/// Replaces characters above U+FFFF, which take two chars, with two that take one each. Lowering their number can't do
/// that, because the string would get shorter.
/// </summary>
internal sealed class SplitWideCharactersPass : IShrinkPass
{
    public string PassName => "split_wide_characters";

    public async ValueTask<bool> TryReduce(ShrinkState state)
    {
        var progress = false;
        var wide = FindWide(state.Nodes);
        for (var size = wide.Count; size > 0; size /= 2)
        {
            var failures = 0;
            for (var skip = 0; skip < wide.Count && (state.Nodes.Count <= ShrinkHelper.Large || failures < ShrinkHelper.MostFailuresInLarge);)
            {
                if (await state.TryUpdate(Split(state.Nodes, [.. wide.Skip(skip).Take(size)])))
                {
                    progress = true;
                    failures = 0;
                    wide = FindWide(state.Nodes);
                }
                else
                {
                    skip += size;
                    failures++;
                }
            }
        }

        return progress;
    }

    /// <summary>
    /// Where the wide characters are. A string has one less node than its length for each of them, and strategies give
    /// them the highest numbers.
    /// </summary>
    internal static List<int> FindWide(IReadOnlyList<IRNode> nodes)
    {
        List<int> wide = [];
        for (var i = 0; i < nodes.Count; i++)
        {
            if (nodes[i].Kind != IRNodeKind.StringLength)
            {
                continue;
            }

            var length = (int)nodes[i].Value;
            var characters = Enumerable.Range(i + 1, Math.Min(length, nodes.Count - i - 1))
                .TakeWhile(j => nodes[j].Kind == IRNodeKind.StringChar)
                .ToList();
            wide.AddRange(characters.OrderByDescending(j => nodes[j].Value).Take(length - characters.Count).Order());
        }

        return wide;
    }

    private static List<IRNode> Split(IReadOnlyList<IRNode> nodes, HashSet<int> wide)
    {
        List<IRNode> candidate = [];
        for (var i = 0; i < nodes.Count; i++)
        {
            var node = wide.Contains(i) ? nodes[i].WithValue(nodes[i].Min) : nodes[i];
            candidate.Add(node);
            if (wide.Contains(i))
            {
                candidate.Add(node);
            }
        }

        return candidate;
    }
}