// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Numerics;
using System.Text.RegularExpressions;

using Microsoft.CodeAnalysis;

namespace Conjecture.Analyzers;

/// <summary>Whether a number type has a value that an attribute gives. <c>AttributeValue.ToNumber</c> in <c>Conjecture.Core</c> decides it when the test runs.</summary>
internal static class NumberFit
{
    private static readonly Regex Number = new(@"^\s*[+-]?(\d+(\.(?<fraction>\d*))?|\.(?<fraction>\d+))\s*$", RegexOptions.CultureInvariant);

    private static readonly Dictionary<string, (BigInteger Min, BigInteger Max)> Whole = new()
    {
        ["SByte"] = (sbyte.MinValue, sbyte.MaxValue),
        ["Byte"] = (byte.MinValue, byte.MaxValue),
        ["Int16"] = (short.MinValue, short.MaxValue),
        ["UInt16"] = (ushort.MinValue, ushort.MaxValue),
        ["Int32"] = (int.MinValue, int.MaxValue),
        ["UInt32"] = (uint.MinValue, uint.MaxValue),
        ["Int64"] = (long.MinValue, long.MaxValue),
        ["UInt64"] = (ulong.MinValue, ulong.MaxValue),
        ["IntPtr"] = (long.MinValue, long.MaxValue),
        ["UIntPtr"] = (ulong.MinValue, ulong.MaxValue),
        ["Int128"] = (-BigInteger.Pow(2, 127), BigInteger.Pow(2, 127) - 1),
        ["UInt128"] = (0, BigInteger.Pow(2, 128) - 1),
    };

    // From half a step above the largest number, Half and float round to infinity.
    private static readonly Dictionary<string, (double Limit, string Max)> Fractional = new()
    {
        ["Half"] = (65520, "65504"),
        ["Single"] = (3.4028235677973366E+38, "3.4028235E+38"),
        ["Double"] = (double.PositiveInfinity, ""),
        ["Decimal"] = (7.9228162514264338E+28, "79228162514264337593543950335"),
    };

    internal static bool IsNumber(ITypeSymbol type)
    {
        return IsBigInteger(type) || (type.ContainingNamespace?.ToDisplayString() == "System" && (Whole.ContainsKey(type.MetadataName) || Fractional.ContainsKey(type.MetadataName)));
    }

    /// <summary>Why a type with <see cref="IsNumber"/> doesn't have <paramref name="value"/>, or <see langword="null"/> if it does, or if only running the test can tell.</summary>
    internal static string? FindProblem(ITypeSymbol type, object value)
    {
        if (value is string text)
        {
            var match = Number.Match(text);
            if (!match.Success)
            {
                // Such as "1e3" or "Infinity", which are rare.
                return text.IndexOfAny(['e', 'E', 'i', 'I', '\u221E']) >= 0 || text.Trim() == "NaN" ? null : "that isn't a number";
            }

            if (IsWhole(type))
            {
                return match.Groups["fraction"].Value.Trim('0').Length > 0 ? $"{Show(type)} has only whole numbers"
                    : CheckWhole(type, BigInteger.Parse(text.Trim().Split('.')[0] is "" or "+" or "-" ? "0" : text.Trim().Split('.')[0], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture));
            }
        }

        return IsWhole(type) ? CheckWhole(type, value) : CheckFractional(type, value);
    }

    private static bool IsWhole(ITypeSymbol type)
    {
        return Whole.ContainsKey(type.MetadataName) || IsBigInteger(type);
    }

    private static bool IsBigInteger(ITypeSymbol type)
    {
        return type.ToDisplayString() == "System.Numerics.BigInteger";
    }

    private static string? CheckWhole(ITypeSymbol type, object value)
    {
        return value is not (double or float) ? CheckWhole(type, value is char letter ? letter : BigInteger.Parse(Convert.ToString(value, CultureInfo.InvariantCulture), CultureInfo.InvariantCulture))
            : Convert.ToDouble(value, CultureInfo.InvariantCulture) is var number && (double.IsNaN(number) || double.IsInfinity(number)) ? DescribeRange(type)
            : number != Math.Floor(number) ? $"{Show(type)} has only whole numbers"
            : CheckWhole(type, new BigInteger(number));
    }

    private static string? CheckWhole(ITypeSymbol type, BigInteger number)
    {
        return Whole.TryGetValue(type.MetadataName, out var limits) && (number < limits.Min || number > limits.Max) ? DescribeRange(type) : null;
    }

    private static string? CheckFractional(ITypeSymbol type, object value)
    {
        var isDecimal = type.MetadataName == "Decimal";
        if (isDecimal && value is string digits)
        {
            return decimal.TryParse(digits, NumberStyles.Float, CultureInfo.InvariantCulture, out _) ? null : DescribeRange(type);
        }

        var number = value is char letter ? letter
            : value is string text ? double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var parsed) ? parsed : 0
            : Convert.ToDouble(value, CultureInfo.InvariantCulture);
        return double.IsNaN(number) || double.IsInfinity(number) ? (isDecimal ? DescribeRange(type) : null)
            : Math.Abs(number) >= Fractional[type.MetadataName].Limit ? DescribeRange(type)
            : null;
    }

    private static string DescribeRange(ITypeSymbol type)
    {
        return IsBigInteger(type) ? $"{Show(type)} has only whole numbers"
            : Whole.TryGetValue(type.MetadataName, out var whole) ? $"{Show(type)} goes from {whole.Min} to {whole.Max}"
            : $"{Show(type)} goes from -{Fractional[type.MetadataName].Max} to {Fractional[type.MetadataName].Max}";
    }

    private static string Show(ITypeSymbol type)
    {
        return type.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat);
    }
}