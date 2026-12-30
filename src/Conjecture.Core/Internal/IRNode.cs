// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

// Derived from the Python Hypothesis library.
// Original copyright: Copyright (c) 2013-present, David R. MacIver and contributors.

namespace Conjecture.Internal;

internal readonly struct IRNode
{
    internal IRNodeKind Kind { get; }
    internal ulong Value { get; }
    internal ulong Min { get; }
    internal ulong Max { get; }

    private IRNode(IRNodeKind kind, ulong value, ulong min, ulong max)
    {
        Kind = kind;
        Value = value;
        Min = min;
        Max = max;
    }

    internal static IRNode For(IRNodeKind kind, ulong value, ulong min, ulong max)
    {
        return new(kind, value, min, max);
    }

    internal static IRNode ForInteger(ulong value, ulong min, ulong max)
    {
        return new(IRNodeKind.Integer, value, min, max);
    }

    internal static IRNode ForBoolean(bool value)
    {
        return new(IRNodeKind.Boolean, value ? 1UL : 0UL, 0UL, 1UL);
    }

    internal static IRNode ForFloat64(ulong value, ulong min, ulong max)
    {
        return new(IRNodeKind.Float64, value, min, max);
    }

    internal static IRNode ForFloat32(ulong value, ulong min, ulong max)
    {
        return new(IRNodeKind.Float32, value, min, max);
    }

    internal static IRNode ForStringLength(ulong value, ulong min, ulong max)
    {
        return new(IRNodeKind.StringLength, value, min, max);
    }

    internal static IRNode ForStringChar(ulong value, ulong min, ulong max)
    {
        return new(IRNodeKind.StringChar, value, min, max);
    }

    internal static IRNode ForCommandStart()
    {
        return new(IRNodeKind.CommandStart, 0UL, 0UL, 0UL);
    }

    internal bool IsIntegerLike =>
        Kind is IRNodeKind.Integer or IRNodeKind.Float64 or IRNodeKind.Float32
             or IRNodeKind.StringLength or IRNodeKind.StringChar;

    internal IRNode WithValue(ulong newValue)
    {
        return Kind switch
        {
            IRNodeKind.Boolean => ForBoolean(newValue != 0),
            IRNodeKind.Float64 => ForFloat64(newValue, Min, Max),
            IRNodeKind.Float32 => ForFloat32(newValue, Min, Max),
            IRNodeKind.StringLength => ForStringLength(newValue, Min, Max),
            IRNodeKind.StringChar => ForStringChar(newValue, Min, Max),
            _ => ForInteger(newValue, Min, Max),
        };
    }
}