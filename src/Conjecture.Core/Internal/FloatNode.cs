// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

namespace Conjecture.Internal;

/// <summary>Reads and writes the number in a floating-point node, whose value is the bits of a float or a double.</summary>
internal static class FloatNode
{
    internal const int MaxDigits = 3;

    // From here on every double is a whole number, and none of them is easy to read.
    private const double LargestSimple = 1L << 53;

    internal static bool Is(IRNode node)
    {
        return node.Kind is IRNodeKind.Float64 or IRNodeKind.Float32;
    }

    internal static double Read(IRNode node)
    {
        return node.Kind == IRNodeKind.Float64 ? BitConverter.UInt64BitsToDouble(node.Value)
            : BitConverter.UInt32BitsToSingle((uint)node.Value);
    }

    internal static IRNode Write(IRNode node, double number)
    {
        return node.WithValue(
            node.Kind == IRNodeKind.Float64 ? BitConverter.DoubleToUInt64Bits(number)
            : BitConverter.SingleToUInt32Bits((float)number));
    }

    /// <summary>
    /// How many decimals the number needs, because 1001 is easier to read than 1000.0000000000001. A whole number and
    /// a node of another kind need none, and <see cref="MaxDigits"/> stands for that many or more.
    /// </summary>
    internal static int Digits(IRNode node)
    {
        if (!Is(node))
        {
            return 0;
        }

        var number = Read(node);
        if (!double.IsFinite(number) || Math.Abs(number) > LargestSimple)
        {
            return MaxDigits;
        }

        var digits = 0;
        while (digits < MaxDigits && Write(node, Math.Round(number, digits)).Value != node.Value)
        {
            digits++;
        }

        return digits;
    }
}