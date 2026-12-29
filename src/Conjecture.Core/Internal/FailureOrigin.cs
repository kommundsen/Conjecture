// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using System.Diagnostics;

namespace Conjecture.Internal;

/// <summary>
/// Tells two failures apart: the type of the exception, and of the exceptions inside it, and the place in the
/// user's code that each one came from. A broken rule of <c>Property.ForAllInterfaceRules</c> has no place, so the rule itself counts.
/// </summary>
internal sealed class FailureOrigin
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

    private readonly List<Place> places = [];

    private FailureOrigin(Exception failure)
    {
        for (var ex = failure; ex is not null; ex = ex.InnerException)
        {
            places.Add(PlaceOf(ex));
        }
    }

    internal static FailureOrigin Of(Exception failure)
    {
        return new(failure);
    }

    internal bool IsSameAs(FailureOrigin other)
    {
        return places.Count == other.places.Count && places.Zip(other.places).All(static pair => pair.First.IsSameAs(pair.Second));
    }

    private static Place PlaceOf(Exception ex)
    {
        if (ex is RuleBrokenException broken)
        {
            return new(ex, broken.Rule, 0, 0);
        }

        var frames = new StackTrace(ex).GetFrames();
        for (var i = 0; i < frames.Length; i++)
        {
            if (DiagnosticMethodInfo.Create(frames[i]) is { } method && IsPlace(method) && !IsCallInChain(frames, i))
            {
                return new(ex, $"{method.DeclaringTypeName}.{method.Name}", frames[i].GetILOffset(), i);
            }
        }

        return new(ex, "", 0, frames.Length);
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

    /// <param name="Failure">The exception.</param>
    /// <param name="Method">The method in the user's code that it came from, or an empty string. The rule, for a broken one.</param>
    /// <param name="Offset">Where in the compiled method.</param>
    /// <param name="FrameIndex">Which frame of the stack trace has the method.</param>
    private sealed record Place(Exception Failure, string Method, int Offset, int FrameIndex)
    {
        internal bool IsSameAs(Place other)
        {
            return Failure.GetType() == other.Failure.GetType()
                && Method == other.Method
                && (Offset == other.Offset || LooksTheSameAs(other));
        }

        /// <summary>
        /// Whether both are in one statement and went through the same methods below it, such as the casts in <c>(decimal)a + (decimal)b</c>.
        /// Their stack traces look the same, so a user can't tell them apart either.
        /// </summary>
        private bool LooksTheSameAs(Place other)
        {
            // Reading line numbers is slow, so this only happens when the offsets differ.
            return Method.Length > 0
                && FrameIndex == other.FrameIndex
                && Statement() is { } statement
                && statement == other.Statement()
                && MethodsBelow().SequenceEqual(other.MethodsBelow());
        }

        /// <summary>Where the statement starts, or <see langword="null"/> without debug symbols.</summary>
        private (string File, int Line, int Column)? Statement()
        {
            var frame = new StackTrace(Failure, fNeedFileInfo: true).GetFrame(FrameIndex);
            return frame?.GetFileName() is { } file ? (file, frame.GetFileLineNumber(), frame.GetFileColumnNumber()) : null;
        }

        private IEnumerable<string> MethodsBelow()
        {
            return new StackTrace(Failure).GetFrames().Take(FrameIndex)
                .Select(static frame => DiagnosticMethodInfo.Create(frame))
                .Select(static method => $"{method?.DeclaringTypeName}.{method?.Name}");
        }
    }
}