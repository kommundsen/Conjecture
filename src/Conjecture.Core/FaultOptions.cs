// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

namespace Conjecture;

/// <summary>Options for <c>Property.ForAllFaults</c>.</summary>
public sealed class FaultOptions
{
    /// <summary>Gets what can go wrong. By default, calls throw, and the token is cancelled if the test uses it.</summary>
    public FaultKinds Kinds { get; init; } = FaultKinds.Default;

    /// <summary>
    /// Gets the function that makes the exception of a failing call. When <see langword="null"/>, that is an <see cref="IOException"/>.
    /// </summary>
    public Func<Exception>? Exception { get; init; }
}
