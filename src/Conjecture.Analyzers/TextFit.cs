// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System;
using System.Globalization;
using System.Text.RegularExpressions;

using Microsoft.CodeAnalysis;

namespace Conjecture.Analyzers;

/// <summary>Whether text in an attribute is a date, time or Guid. <c>AttributeValue.Parse</c> in <c>Conjecture.Core</c> decides it when the test runs.</summary>
internal static class TextFit
{
    // The .NET Framework, which Visual Studio runs analyzers on, refuses more digits than .NET does.
    private static readonly Regex ManyDigits = new(@"\.\d{8}", RegexOptions.CultureInvariant);

    /// <summary>
    /// Whether <paramref name="type"/> can't have <paramref name="text"/>, such as <c>2026-02-30</c>. The compiler has no
    /// <c>DateOnly</c> or <c>TimeOnly</c>. What <c>DateTime</c> can't read, they can't read either, but they refuse more than it does.
    /// </summary>
    internal static bool IsWrong(ITypeSymbol type, string text)
    {
        return type.ToDisplayString() switch
        {
            "System.DateOnly" or "System.TimeOnly" or "System.DateTime" or "System.DateTimeOffset" =>
                !DateTime.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out _) && !ManyDigits.IsMatch(text),
            "System.TimeSpan" => !TimeSpan.TryParse(text, CultureInfo.InvariantCulture, out _),
            "System.Guid" => !Guid.TryParse(text, out _),
            _ => false,
        };
    }
}
