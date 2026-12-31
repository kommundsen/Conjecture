// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

using Conjecture.Internal;

namespace Conjecture;

/// <summary>A value that a property fails for, from <c>Property.FindCounterexample</c>.</summary>
/// <typeparam name="T">The type of the value.</typeparam>
public sealed class Counterexample<T>
{
    internal Counterexample(T value, Exception exception, bool isFullyShrunk)
    {
        Value = value;
        Exception = exception;
        IsFullyShrunk = isFullyShrunk;
    }

    /// <summary>Gets the value. It is made again after the assertion ran, so it doesn't have changes that the assertion made to it.</summary>
    public T Value { get; }

    /// <summary>Gets what the assertion threw for the value. An assertion that returned <see langword="false"/> has an exception too.</summary>
    public Exception Exception { get; }

    /// <summary>
    /// Gets whether the search for smaller ones was finished. It is <see langword="false"/> while the search still runs, and when a
    /// cancellation or a time limit ended it.
    /// </summary>
    public bool IsFullyShrunk { get; }

    /// <summary>Shows the value like the message of a failing test does.</summary>
    /// <returns>The value as text.</returns>
    public override string ToString()
    {
        return ValueDisplay.Format(Value);
    }
}