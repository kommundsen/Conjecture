// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

namespace Conjecture.Internal;

/// <summary>Makes floating-point numbers easier to read: positive, with few decimals, and as close to zero as they can be.</summary>
internal sealed class FloatSimplificationPass : IShrinkPass
{
    public string PassName => "float_simplification";

    public async ValueTask<bool> TryReduce(ShrinkState state)
    {
        var progress = false;
        for (var i = 0; i < state.Nodes.Count; i++)
        {
            if (FloatNode.Is(state.Nodes[i]) && state.Nodes[i].Value != 0)
            {
                progress |= await TrySimplify(state, i);
            }
        }

        return progress;
    }

    private static async ValueTask<bool> TrySimplify(ShrinkState state, int index)
    {
        if (await TryNumber(state, index, 0))
        {
            return true;
        }

        var number = FloatNode.Read(state.Nodes[index]);
        if (double.IsNaN(number))
        {
            return false;
        }

        var progress = double.IsNegative(number) && await TryNumber(state, index, -number);
        if (double.IsInfinity(number))
        {
            return await TryNumber(state, index, LargestFinite(state.Nodes[index])) || progress;
        }

        progress |= await TryFewerDigits(state, index);
        progress |= await TryLower(state, index);
        return progress;
    }

    private static async ValueTask<bool> TryFewerDigits(ShrinkState state, int index)
    {
        var digits = FloatNode.Digits(state.Nodes[index]);
        var number = FloatNode.Read(state.Nodes[index]);
        for (var fewer = 0; fewer < digits; fewer++)
        {
            var scale = Math.Pow(10, fewer);
            if (await TryNumber(state, index, Math.Truncate(number * scale) / scale)
                || await TryNumber(state, index, (Math.Truncate(number * scale) + Math.Sign(number)) / scale))
            {
                return true;
            }
        }

        return false;
    }

    private static async ValueTask<bool> TryLower(ShrinkState state, int index)
    {
        var number = FloatNode.Read(state.Nodes[index]);
        var digits = FloatNode.Digits(state.Nodes[index]);
        if (digits == FloatNode.MaxDigits)
        {
            return await TryNumber(state, index, number / 2);
        }

        // Counts in tenths or hundredths if the number has decimals.
        var scale = Math.Pow(10, digits);
        var steps = (ulong)Math.Round(Math.Abs(number) * scale);
        return await ShrinkHelper.Lower(steps, 0, 1, value => TryNumber(state, index, Math.CopySign(value / scale, number)));
    }

    private static async ValueTask<bool> TryNumber(ShrinkState state, int index, double number)
    {
        var node = state.Nodes[index];
        var simpler = FloatNode.Write(node, number);
        return ShrinkHelper.IsSimpler([simpler], [node]) && await state.TryUpdate(ShrinkHelper.Replace(state.Nodes, index, simpler));
    }

    private static double LargestFinite(IRNode node)
    {
        return Math.CopySign(
            node.Kind == IRNodeKind.Float64 ? double.MaxValue : float.MaxValue,
            FloatNode.Read(node));
    }
}