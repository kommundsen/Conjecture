// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Diagnostics;
using System.Text;

namespace Conjecture.Internal;

/// <summary>
/// Tells two failures apart: the type of the exception, and of the exceptions inside it, and the place in the
/// user's code that each one came from.
/// </summary>
internal static class FailureOrigin
{
    // Assertion libraries throw from many places for one assertion, so the place is the first frame outside them.
    private static readonly string[] LibraryPrefixes =
    [
        "System.",
        "Microsoft.",
        "xunit.",
        "nunit.",
        "MSTest.",
        "MSTestAdapter.",
        "Shouldly",
        "FluentAssertions",
        "AwesomeAssertions",
    ];

    internal static readonly string[] ConjectureAssemblies =
    [
        "Conjecture.Core",
        "Conjecture.Xunit.V3",
        "Conjecture.NUnit",
        "Conjecture.MSTest",
    ];

    internal static string Of(Exception failure)
    {
        StringBuilder origin = new();
        for (var ex = failure; ex is not null; ex = ex.InnerException)
        {
            origin.Append(ex.GetType().FullName).Append('@').AppendLine(PlaceOf(ex));
        }

        return origin.ToString();
    }

    private static string PlaceOf(Exception ex)
    {
        var frames = new StackTrace(ex).GetFrames();
        for (var i = 0; i < frames.Length; i++)
        {
            if (DiagnosticMethodInfo.Create(frames[i]) is { } method && IsPlace(method) && !IsCallInChain(frames, i))
            {
                return $"{method.DeclaringTypeName}.{method.Name}+{frames[i].GetILOffset()}";
            }
        }

        return "";
    }

    /// <summary>A compiled expression has no type and a new name each time, so every query of EF Core would be another place.</summary>
    private static bool IsPlace(DiagnosticMethodInfo method)
    {
        return !string.IsNullOrEmpty(method.DeclaringTypeName) && !IsLibrary(method.DeclaringAssemblyName);
    }

    /// <summary>
    /// Whether the method is a lambda from <see cref="CallChainConfiguration"/>. Which calls a chain has is part of the input, so the same bug
    /// stays the same when a chain ends with another call.
    /// </summary>
    private static bool IsCallInChain(StackFrame[] frames, int index)
    {
        return index + 1 < frames.Length
            && DiagnosticMethodInfo.Create(frames[index + 1])?.DeclaringTypeName is { } caller
            && (caller.StartsWith(typeof(CallChainConfiguration).FullName!, StringComparison.Ordinal)
                || caller.StartsWith(typeof(ChainLink).FullName!, StringComparison.Ordinal));
    }

    private static bool IsLibrary(string assemblyName)
    {
        var name = assemblyName.Split(',')[0];
        return ConjectureAssemblies.Contains(name)
            || LibraryPrefixes.Any(prefix => name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase));
    }
}