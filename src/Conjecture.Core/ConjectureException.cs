// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

// Derived from the Python Hypothesis library.
// Original copyright: Copyright (c) 2013-present, David R. MacIver and contributors.

namespace Conjecture.Core;

/// <summary>Thrown when a Conjecture health check fails (e.g., too many unsatisfied assumptions).</summary>
public sealed class ConjectureException : Exception
{
    /// <summary>Creates an exception with a message.</summary>
    /// <param name="message">What went wrong.</param>
    public ConjectureException(string message) : base(message)
    {
    }

    internal ConjectureException(string message, Exception? innerException) : base(message, innerException)
    {
    }
}
