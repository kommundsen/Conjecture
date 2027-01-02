// Copyright (c) 2026 Kim Ommundsen. Licensed under the MPL-2.0.
// See LICENSE.txt in the project root or https://mozilla.org/MPL/2.0/

// Derived from the Python Hypothesis library.
// Original copyright: Copyright (c) 2013-present, David R. MacIver and contributors.

namespace Conjecture;

/// <summary>
/// Thrown when a run stops early: a deadline passed, assumptions rejected too many examples, or the test is set up wrong, such as
/// with a <c>[FromMethod]</c> that names no method, an <c>Override</c> without effect or a limit of <c>Property.Label</c> that isn't a share. <c>Sample</c> and <c>Stream</c> throw it when a strategy finds no value.
/// </summary>
public sealed class ConjectureException : Exception
{
    internal ConjectureException(string message, Exception? innerException = null) : base(message, innerException)
    {
    }
}