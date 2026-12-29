// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

// Derived from the Python Hypothesis library.
// Original copyright: Copyright (c) 2013-present, David R. MacIver and contributors.

namespace Conjecture.Internal;

internal sealed class StringAwarePass : IShrinkPass
{
    public string PassName => "string_aware";

    private const ulong ACodepoint = 'a';
    private const ulong SpaceCodepoint = 32;
    private static readonly ulong[] CharTargets = [ACodepoint, SpaceCodepoint];

    public async ValueTask<bool> TryReduce(ShrinkState state)
    {
        for (var i = 0; i < state.Nodes.Count; i++)
        {
            if (state.Nodes[i].Kind == IRNodeKind.StringLength && await TryReduceLength(state, i))
            {
                return true;
            }
        }

        var progress = false;
        StuckNodes stuck = new();
        for (var i = 0; i < state.Nodes.Count; i++)
        {
            var node = state.Nodes[i];
            if (node.Kind == IRNodeKind.StringChar && !stuck.IsStuck(state, node))
            {
                var isLowered = await TryShrinkChar(state, i);
                stuck.Note(node, isLowered);
                progress |= isLowered;
            }
        }

        return progress;
    }

    private static async ValueTask<bool> TryReduceLength(ShrinkState state, int lenIndex)
    {
        var lenNode = state.Nodes[lenIndex];
        var currentLen = lenNode.Value;
        if (currentLen <= lenNode.Min)
        {
            return false;
        }

        var charStart = lenIndex + 1;
        var charCount = 0;
        while (charStart + charCount < state.Nodes.Count
               && state.Nodes[charStart + charCount].Kind == IRNodeKind.StringChar
               && (ulong)charCount < currentLen)
        {
            charCount++;
        }

        // Another pass removed as many characters as it could, so of a long string, only a few lengths are worth a try.
        var newLen = currentLen;
        var shortest = charCount > ShrinkHelper.Large ? Math.Max(lenNode.Min, currentLen - ShrinkHelper.MostFailuresInLarge) : lenNode.Min;
        while (newLen > shortest)
        {
            newLen--;
            var toRemove = (int)(currentLen - newLen);
            if (toRemove > charCount)
            {
                break;
            }

            var keepChars = charCount - toRemove;
            var afterChars = charStart + charCount;
            var candidate = new IRNode[lenIndex + 1 + keepChars + (state.Nodes.Count - afterChars)];
            for (var k = 0; k < lenIndex; k++)
            {
                candidate[k] = state.Nodes[k];
            }
            candidate[lenIndex] = IRNode.ForStringLength(newLen, lenNode.Min, lenNode.Max);
            for (var k = 0; k < keepChars; k++)
            {
                candidate[lenIndex + 1 + k] = state.Nodes[charStart + k];
            }
            var dstStart = lenIndex + 1 + keepChars;
            for (var k = 0; k < state.Nodes.Count - afterChars; k++)
            {
                candidate[dstStart + k] = state.Nodes[afterChars + k];
            }

            if (await state.TryUpdate(candidate))
            {
                return true;
            }
        }
        return false;
    }

    private static async ValueTask<bool> TryShrinkChar(ShrinkState state, int charIndex)
    {
        var charNode = state.Nodes[charIndex];
        foreach (var target in CharTargets)
        {
            if (target >= charNode.Value || target < charNode.Min || target > charNode.Max)
            {
                continue;
            }
            IRNode[] candidate = [.. state.Nodes];
            candidate[charIndex] = IRNode.ForStringChar(target, charNode.Min, charNode.Max);
            if (await state.TryUpdate(candidate))
            {
                return true;
            }
        }
        return false;
    }
}