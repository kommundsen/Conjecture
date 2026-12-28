// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

namespace Conjecture;

/// <summary>What goes wrong in the runs of <c>Property.ForAllFaults</c>.</summary>
[Flags]
public enum FaultKinds
{
    /// <summary>A call throws instead of doing its work.</summary>
    Exceptions = 1,

    /// <summary>
    /// <see cref="Faults.CancellationToken"/> is cancelled right before a call, or right after it. Only for tests that use the token.
    /// </summary>
    Cancellation = 2,

    /// <summary>
    /// A call does its work and then throws, as when a connection breaks before the answer arrives. Few programs can undo such a call, so
    /// <see cref="Default"/> leaves this out. Use it for code that must be safe to try again.
    /// </summary>
    LostAnswers = 4,

    /// <summary><see cref="Exceptions"/> and <see cref="Cancellation"/>.</summary>
    Default = Exceptions | Cancellation,
}
