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
        foreach (var frame in new StackTrace(ex).GetFrames())
        {
            if (DiagnosticMethodInfo.Create(frame) is { } method && !IsLibrary(method.DeclaringAssemblyName))
            {
                return $"{method.DeclaringTypeName}.{method.Name}+{frame.GetILOffset()}";
            }
        }

        return "";
    }

    private static bool IsLibrary(string assemblyName)
    {
        var name = assemblyName.Split(',')[0];
        return ConjectureAssemblies.Contains(name)
            || LibraryPrefixes.Any(prefix => name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase));
    }
}