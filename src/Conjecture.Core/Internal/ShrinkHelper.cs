// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Numerics;

namespace Conjecture.Internal;

internal static class ShrinkHelper
{
    /// <summary>
    /// In a larger example or collection, each run takes long and trying every position would take hours. So the parts to change don't
    /// overlap, and after <see cref="MostFailuresInLarge"/> in a row, smaller parts are next.
    /// </summary>
    internal const int Large = 1_000;

    internal const int MostFailuresInLarge = 30;

    /// <summary>A hash of everything that decides which example the nodes stand for.</summary>
    internal static UInt128 Hash(IReadOnlyList<IRNode> nodes)
    {
        var upper = 0x9E3779B97F4A7C15UL;
        var lower = 0xC2B2AE3D27D4EB4FUL;
        for (var i = 0; i < nodes.Count; i++)
        {
            Add((ulong)nodes[i].Kind);
            Add(nodes[i].Value);
        }

        return new(upper, lower);

        void Add(ulong value)
        {
            upper = (BitOperations.RotateLeft(upper, 27) ^ Mix(value)) * 0x9FB21C651E98DF25UL;
            lower = (BitOperations.RotateLeft(lower, 31) ^ Mix(value + 0x165667B19E3779F9UL)) * 0xD6E8FEB86659FD93UL;
        }
    }

    /// <summary>Spreads a number over all bits, so that numbers close to each other get very different results.</summary>
    internal static ulong Mix(ulong value)
    {
        value = (value ^ (value >> 30)) * 0xBF58476D1CE4E5B9UL;
        value = (value ^ (value >> 27)) * 0x94D049BB133111EBUL;
        return value ^ (value >> 31);
    }

    /// <summary>
    /// Whether an example is simpler than another: it has fewer nodes, or as many and the first one that differs is simpler.
    /// A string counts by its length, or it would fill up with characters that take two chars.
    /// </summary>
    internal static bool IsSimpler(IReadOnlyList<IRNode> nodes, IReadOnlyList<IRNode> other)
    {
        var size = Size(nodes);
        var otherSize = Size(other);
        if (size != otherSize)
        {
            return size < otherSize;
        }

        for (var i = 0; i < Math.Min(nodes.Count, other.Count); i++)
        {
            var order = (FloatNode.Digits(nodes[i]), nodes[i].Value).CompareTo((FloatNode.Digits(other[i]), other[i].Value));
            if (order != 0)
            {
                return order < 0;
            }
        }

        return false;
    }

    private static ulong Size(IReadOnlyList<IRNode> nodes)
    {
        var size = 0UL;
        for (var i = 0; i < nodes.Count; i++)
        {
            size += nodes[i].Kind switch
            {
                IRNodeKind.StringLength => 1 + nodes[i].Value,
                IRNodeKind.StringChar => 0,
                _ => 1,
            };
        }

        return size;
    }

    /// <summary>
    /// Lowers a number by a multiple of <paramref name="step"/>, as far as <paramref name="tryValue"/> accepts it.
    /// Costs one call when a single step isn't accepted, and otherwise one for each bit of the distance.
    /// </summary>
    internal static async ValueTask<bool> Lower(ulong value, ulong min, ulong step, Func<ulong, ValueTask<bool>> tryValue)
    {
        var tooMany = (value - min) / step;
        if (tooMany == 0 || !await tryValue(value - step))
        {
            return false;
        }

        if (tooMany == 1 || await tryValue(value - (tooMany * step)))
        {
            return true;
        }

        var accepted = 1UL;
        while (tooMany - accepted > 1)
        {
            var middle = accepted + ((tooMany - accepted) / 2);
            if (await tryValue(value - (middle * step)))
            {
                accepted = middle;
            }
            else
            {
                tooMany = middle;
            }
        }

        return true;
    }

    /// <summary>Lowers the nodes at <paramref name="indices"/> together. They all have the same value.</summary>
    internal static async ValueTask<bool> Lower(ShrinkState state, int[] indices, ulong step)
    {
        // An earlier success can leave fewer nodes.
        if (indices.Any(i => i >= state.Nodes.Count))
        {
            return false;
        }

        var node = state.Nodes[indices[0]];
        return await Lower(node.Value, indices.Max(i => state.Nodes[i].Min), step, value => TrySet(state, indices, value));
    }

    internal static async ValueTask<bool> TrySet(ShrinkState state, int[] indices, ulong value)
    {
        IRNode[] candidate = [.. state.Nodes];
        foreach (var i in indices)
        {
            // A smaller size leaves fewer nodes.
            if (i >= candidate.Length)
            {
                return false;
            }

            var node = candidate[i];
            candidate[i] = node.WithValue(value);

            // Most floating-point numbers in between need more decimals, which is never simpler.
            if (FloatNode.Digits(candidate[i]) > FloatNode.Digits(node))
            {
                return false;
            }
        }

        return await state.TryUpdate(candidate);
    }

    internal static IRNode[] Replace(IReadOnlyList<IRNode> nodes, int index, IRNode replacement)
    {
        var arr = new IRNode[nodes.Count];
        for (var i = 0; i < nodes.Count; i++)
        {
            arr[i] = i == index ? replacement : nodes[i];
        }

        return arr;
    }

    internal static IRNode[] Without(IReadOnlyList<IRNode> nodes, int index)
    {
        var arr = new IRNode[nodes.Count - 1];
        var dst = 0;
        for (var i = 0; i < nodes.Count; i++)
        {
            if (i != index)
            {
                arr[dst++] = nodes[i];
            }
        }

        return arr;
    }

    /// <summary>
    /// Whether removing the nodes from <paramref name="start"/> leaves the same as removing as many from the one before it, such as in a
    /// long row of zeros. That was tried already, and finding out by comparing whole candidates takes long for thousands of nodes.
    /// </summary>
    internal static bool LeavesSameAsBefore(IReadOnlyList<IRNode> nodes, int start, int length)
    {
        return start > 0
            && nodes[start - 1].Kind == nodes[start + length - 1].Kind
            && nodes[start - 1].Value == nodes[start + length - 1].Value;
    }

    internal static IRNode[] WithoutInterval(IReadOnlyList<IRNode> nodes, int start, int length)
    {
        var arr = new IRNode[nodes.Count - length];
        var dst = 0;
        for (var i = 0; i < nodes.Count; i++)
        {
            if (i < start || i >= start + length)
            {
                arr[dst++] = nodes[i];
            }
        }
        return arr;
    }
}